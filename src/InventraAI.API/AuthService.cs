using System.Data;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using InventraAI.Contracts;
using InventraAI.Domain;
using InventraAI.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

internal static class Roles
{
    public const string Administrator = "System Administrator";
    public const string Manager = "Manager";
    public const string Employee = "Warehouse Employee";
    public const string Auditor = "Auditor";
    public static readonly string[] All = [Administrator, Manager, Employee, "Accountant", Auditor, "Read Only User"];
}

internal sealed class AuthService(InventoryDb db, UserManager<IdentityUser> users,
    SignInManager<IdentityUser> signIn, SymmetricSecurityKey key, TimeProvider time)
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration config)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
            if (!await roles.RoleExistsAsync(role))
                Ensure(await roles.CreateAsync(new IdentityRole(role)));

        var password = config["Bootstrap:Password"];
        var email = config["Bootstrap:Email"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return;
        var users = services.GetRequiredService<UserManager<IdentityUser>>();
        if (await users.FindByEmailAsync(email) is null)
        {
            var user = new IdentityUser { UserName = email, Email = email };
            Ensure(await users.CreateAsync(user, password));
            Ensure(await users.AddToRoleAsync(user, Roles.Administrator));
        }
    }

    public async Task<TokenPair?> LoginAsync(SignInRequest input)
    {
        if (string.IsNullOrWhiteSpace(input.Login) || input.Login.Length > 256 ||
            string.IsNullOrEmpty(input.Password) || input.Password.Length > 1024)
            return null;
        var user = await users.FindByNameAsync(input.Login.Trim()) ?? await users.FindByEmailAsync(input.Login.Trim());
        if (user is null)
            return null;
        var result = await signIn.CheckPasswordSignInAsync(user, input.Password, lockoutOnFailure: true);
        var now = time.GetUtcNow();
        db.Audit.Add(new AuditEntry(Guid.NewGuid(), user.Id,
            result.Succeeded ? "Auth.Login" : result.IsLockedOut ? "Auth.Locked" : "Auth.Failed",
            user.Id, now));
        var tokens = result.Succeeded ? await IssueAsync(user, Guid.NewGuid(), now.AddDays(7)) : null;
        await db.SaveChangesAsync();
        return tokens;
    }

    public async Task<TokenPair?> RefreshAsync(string? token, CancellationToken ct)
    {
        if (token is null || token.Length != 64)
            return null;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var id = Hash(token);
        var family = await db.Sessions.Where(s => s.Id == id).Select(s => (Guid?)s.FamilyId).SingleOrDefaultAsync(ct);
        if (family is null)
            return null;

        await LockFamilyAsync(family.Value, ct);
        var session = await db.Sessions.SingleAsync(s => s.Id == id, ct);
        if (session.Revoked || session.ExpiresAt <= time.GetUtcNow())
            return null;
        if (session.Used)
        {
            await RevokeFamilyAsync(session.FamilyId, ct);
            db.Audit.Add(new AuditEntry(Guid.NewGuid(), session.UserId, "Auth.RefreshReuse",
                session.FamilyId.ToString(), time.GetUtcNow()));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return null;
        }

        var user = await users.FindByIdAsync(session.UserId);
        if (user is null)
            return null;
        session.Used = true;
        var tokens = await IssueAsync(user, session.FamilyId, session.ExpiresAt);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return tokens;
    }

    public async Task LogoutAsync(Guid family, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockFamilyAsync(family, ct);
        await RevokeFamilyAsync(family, ct);
        await transaction.CommitAsync(ct);
    }

    private Task LockFamilyAsync(Guid family, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({family.ToString()}, 0))", ct);

    private Task RevokeFamilyAsync(Guid family, CancellationToken ct) =>
        db.Sessions.Where(s => s.FamilyId == family).ExecuteUpdateAsync(update =>
            update.SetProperty(s => s.Revoked, true), ct);

    private async Task<TokenPair> IssueAsync(IdentityUser user, Guid family, DateTimeOffset expiry)
    {
        var now = time.GetUtcNow();
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.UserName!),
            new("sid", family.ToString())
        };
        claims.AddRange((await users.GetRolesAsync(user)).Select(role => new Claim(ClaimTypes.Role, role)));
        var jwt = new JwtSecurityToken("InventraAI", "InventraAI.Desktop", claims,
            now.UtcDateTime, now.AddMinutes(10).UtcDateTime, new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        var refresh = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        db.Sessions.Add(new RefreshSession { Id = Hash(refresh), UserId = user.Id, FamilyId = family, ExpiresAt = expiry });
        return new TokenPair(new JwtSecurityTokenHandler().WriteToken(jwt), refresh);
    }

    public static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InventoryRuleException(string.Join(" ", result.Errors.Select(error => error.Description)));
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

internal static class AuthEndpoints
{
    public static void MapAuth(this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth");
        auth.MapPost("/login", async (SignInRequest input, AuthService service) =>
            await service.LoginAsync(input) is { } tokens ? Results.Ok(tokens) : Results.Unauthorized())
            .RequireRateLimiting("auth");
        auth.MapPost("/refresh", async (RefreshRequest input, AuthService service, CancellationToken ct) =>
            await service.RefreshAsync(input.RefreshToken, ct) is { } tokens ? Results.Ok(tokens) : Results.Unauthorized())
            .RequireRateLimiting("auth");
        auth.MapGet("/me", async (ClaimsPrincipal user, InventoryDb db, CancellationToken ct) =>
        {
            var admin = user.IsInRole(Roles.Administrator);
            var catalog = admin || user.IsInRole(Roles.Manager);
            return new SessionProfile(user.Identity!.Name!, catalog, catalog || user.IsInRole(Roles.Employee), admin,
                catalog || user.IsInRole("Accountant") || user.IsInRole(Roles.Auditor),
                admin || user.IsInRole(Roles.Auditor),
                await db.Products.AnyAsync(p => p.Sku == "DEMO-001", ct));
        }).RequireAuthorization();
        auth.MapPost("/logout", async (ClaimsPrincipal user, AuthService service, CancellationToken ct) =>
        {
            await service.LogoutAsync(Guid.Parse(user.FindFirstValue("sid")!), ct);
            return Results.NoContent();
        }).RequireAuthorization();
    }
}
