using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using InventraAI.Application;
using InventraAI.Domain;
using InventraAI.Infrastructure;
using InventraAI.Infrastructure.AI;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Serilog;

if (args is ["--health-probe"])
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        using var response = await probe.GetAsync("http://127.0.0.1:8080/health");
        Environment.ExitCode = response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
    {
        Environment.ExitCode = 1;
    }
    return;
}

var builder = WebApplication.CreateBuilder(args);
var key = builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("Set Jwt__Key.");
if (Encoding.UTF8.GetByteCount(key) < 32)
    throw new InvalidOperationException("Jwt__Key requires at least 32 bytes.");
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
var connection = builder.Configuration.GetConnectionString("Inventory")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Inventory.");
builder.Services.AddDbContext<InventoryDb>(options => options.UseNpgsql(connection,
    postgres => postgres.MigrationsAssembly(typeof(Program).Assembly.FullName)));
builder.Services.AddIdentityCore<IdentityUser>(options =>
{
    options.Password.RequiredLength = 12;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.User.RequireUniqueEmail = true;
}).AddRoles<IdentityRole>().AddSignInManager().AddEntityFrameworkStores<InventoryDb>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = "InventraAI",
        ValidateAudience = true, ValidAudience = "InventraAI.Desktop",
        IssuerSigningKey = signingKey, ValidateIssuerSigningKey = true,
        ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(15)
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var subject = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(context.Principal?.FindFirstValue("sid"), out var family))
            {
                context.Fail("Invalid session");
                return;
            }
            var db = context.HttpContext.RequestServices.GetRequiredService<InventoryDb>();
            var now = DateTimeOffset.UtcNow;
            if (!await db.Sessions.AnyAsync(s => s.UserId == subject && s.FamilyId == family
                && !s.Revoked && !s.Used && s.ExpiresAt > now, context.HttpContext.RequestAborted))
                context.Fail("Inactive session");
        }
    };
});
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("admin", p => p.RequireRole(Roles.Administrator))
    .AddPolicy("catalog", p => p.RequireRole(Roles.Administrator, Roles.Manager))
    .AddPolicy("stock-write", p => p.RequireRole(Roles.Administrator, Roles.Manager, Roles.Employee))
    .AddPolicy("export", p => p.RequireRole(Roles.Administrator, Roles.Manager, Roles.Auditor, "Accountant"))
    .AddPolicy("audit", p => p.RequireRole(Roles.Administrator, Roles.Auditor));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("assistant", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 6, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddSingleton(signingKey);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IStockStore, EfStockStore>();
builder.Services.AddScoped<StockService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddProblemDetails();
var assistantProvider = builder.Configuration["AI:Provider"];
var assistantModel = builder.Configuration["AI:Model"];
if (!string.IsNullOrWhiteSpace(assistantProvider) && !string.IsNullOrWhiteSpace(assistantModel))
{
    var apiKey = builder.Configuration["AI:ApiKey"];
    var ollamaUri = new Uri(builder.Configuration["AI:OllamaUrl"] ?? "http://localhost:11434/");
    if (assistantProvider is not ("OpenAI" or "Gemini" or "Ollama") ||
        (assistantProvider != "Ollama" && string.IsNullOrWhiteSpace(apiKey)))
        throw new InvalidOperationException("Check AI provider and credentials.");
    builder.Services.AddSingleton(new AssistantOptions(assistantProvider, assistantModel, apiKey, ollamaUri));
    builder.Services.AddHttpClient<IInventoryAssistant, InventoryAssistant>(client =>
        client.Timeout = TimeSpan.FromSeconds(45));
}
builder.Services.AddOpenApi();
builder.Services.AddSerilog(config => config.WriteTo.Console());
var app = builder.Build();
app.UseExceptionHandler();
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (InventoryRuleException error)
    {
        await Results.Problem(error.Message, statusCode: 400).ExecuteAsync(context);
    }
    catch (StockCountConflictException)
    {
        await Results.Problem("The recorded quantity has changed since the count began.", statusCode: 409)
            .ExecuteAsync(context);
    }
    catch (DbUpdateConcurrencyException)
    {
        await Results.Problem("Concurrent update. Refresh and retry.", statusCode: 409).ExecuteAsync(context);
    }
    catch (DbUpdateException error) when (error.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation })
    {
        await Results.Problem("Duplicate operation or invalid reference.", statusCode: 409).ExecuteAsync(context);
    }
});
app.UseSerilogRequestLogging();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
if (app.Environment.IsDevelopment())
    app.MapOpenApi();
app.MapGet("/health", async (InventoryDb db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok() : Results.StatusCode(503));
app.MapAuth();
app.MapInventory();
app.MapOrders();
if (app.Configuration.GetValue<bool>("Database:Migrate"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var services = scope.ServiceProvider;
    await services.GetRequiredService<InventoryDb>().Database.MigrateAsync();
    await AuthService.InitializeAsync(services, app.Configuration);
    if (app.Configuration.GetValue<bool>("Demo:Seed"))
        await DemoSeed.RunAsync(services.GetRequiredService<InventoryDb>(), services.GetRequiredService<TimeProvider>());
}
app.Run();

public partial class Program;
