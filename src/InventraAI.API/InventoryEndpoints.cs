using System.Security.Claims;
using System.Text.Json;
using InventraAI.Application;
using InventraAI.Contracts;
using InventraAI.Domain;
using InventraAI.Infrastructure;
using InventraAI.Infrastructure.Reporting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

internal static class InventoryEndpoints
{
    public static void MapInventory(this WebApplication app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapGet("/products", async (string? search, int? page, InventoryDb db, CancellationToken ct) =>
        {
            var query = db.Products.AsNoTracking().Where(p => !p.Archived);
            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(p => p.Name.ToLower().Contains(search.ToLower()) || p.Sku.Contains(search.ToUpper()));
            return await query.OrderBy(p => p.Sku).Skip(Offset(page)).Take(100)
                .Select(p => new ProductDto(p.Id, p.Sku, p.Name, p.Category, p.Supplier, p.Minimum)).ToListAsync(ct);
        });
        api.MapPost("/products", async (ProductInput input, InventoryDb db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var product = new Product { Sku = Required(input.Sku, 60).ToUpperInvariant(), Name = Required(input.Name, 180) };
            UpdateProduct(product, input);
            db.Products.Add(product);
            AddAudit(db, user, "Products.Created", product.Id);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/products/{product.Id}", ToDto(product));
        }).RequireAuthorization("catalog");
        api.MapGet("/products/{id:guid}", async (Guid id, InventoryDb db, CancellationToken ct) =>
            await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id && !p.Archived, ct) is { } p
                ? Results.Ok(ToDto(p)) : Results.NotFound());
        api.MapPut("/products/{id:guid}", async (Guid id, ProductInput input, InventoryDb db,
            ClaimsPrincipal user, CancellationToken ct) =>
        {
            var product = await db.Products.SingleOrDefaultAsync(p => p.Id == id && !p.Archived, ct);
            if (product is null)
                return Results.NotFound();
            if (product.Sku != Required(input.Sku, 60).ToUpperInvariant())
                throw new InventoryRuleException("SKU cannot be changed.");
            UpdateProduct(product, input);
            AddAudit(db, user, "Products.Updated", id);
            await db.SaveChangesAsync(ct);
            return Results.Ok(ToDto(product));
        }).RequireAuthorization("catalog");
        api.MapDelete("/products/{id:guid}", async (Guid id, InventoryDb db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await LockProductAsync(db, id, ct);
            var product = await db.Products.SingleOrDefaultAsync(p => p.Id == id && !p.Archived, ct);
            if (product is null)
                return Results.NotFound();
            if (await db.Balances.AnyAsync(b => b.ProductId == id && b.Quantity > 0, ct) ||
                await db.Orders.AnyAsync(o => o.ProductId == id && (o.Status == OrderStatus.Pending ||
                    o.Status == OrderStatus.Approved), ct))
                return Results.Conflict();
            product.Archived = true;
            AddAudit(db, user, "Products.Archived", id);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("catalog");

        api.MapGet("/warehouses", async (InventoryDb db, ClaimsPrincipal user, CancellationToken ct) =>
            await VisibleWarehouses(db, user).OrderBy(w => w.Name)
                .Select(w => new WarehouseDto(w.Id, w.Name)).ToListAsync(ct));
        api.MapPost("/warehouses", async (WarehouseInput input, InventoryDb db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var warehouse = new Warehouse { Name = Required(input.Name, 150) };
            db.Warehouses.Add(warehouse);
            AddAudit(db, user, "Warehouses.Created", warehouse.Id);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new WarehouseDto(warehouse.Id, warehouse.Name));
        }).RequireAuthorization("admin");
        api.MapGet("/users", async (InventoryDb db, int? page, CancellationToken ct) =>
            await db.Users.AsNoTracking().OrderBy(u => u.UserName).Skip(Offset(page)).Take(100)
                .Select(u => new UserDto(u.Id, u.UserName!, u.Email!)).ToListAsync(ct))
            .RequireAuthorization("admin");
        api.MapPost("/users", async (UserInput input, UserManager<IdentityUser> users, InventoryDb db,
            ClaimsPrincipal actor, CancellationToken ct) =>
        {
            if (!Roles.All.Contains(input.Role))
                throw new InventoryRuleException("Select a supported role.");
            var user = new IdentityUser { UserName = Required(input.Login, 256), Email = Required(input.Email, 256) };
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            AuthService.Ensure(await users.CreateAsync(user, Required(input.Password, 1024, trim: false)));
            AuthService.Ensure(await users.AddToRoleAsync(user, input.Role));
            db.Audit.Add(new AuditEntry(Guid.NewGuid(), Subject(actor), "Users.Created", user.Id, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.Ok(new UserDto(user.Id, user.UserName, user.Email));
        }).RequireAuthorization("admin");
        api.MapPost("/users/warehouse-access", async (WarehouseGrant input, InventoryDb db,
            ClaimsPrincipal user, CancellationToken ct) =>
        {
            db.WarehouseAccess.Add(new WarehouseAccess(Required(input.UserId, 450), input.WarehouseId));
            AddAudit(db, user, "Warehouses.Granted", input.WarehouseId);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("admin");

        api.MapGet("/dashboard", DashboardAsync);
        api.MapGet("/assistant/status", (HttpContext context) =>
            Results.Ok(context.RequestServices.GetService<IInventoryAssistant>() is not null));
        api.MapPost("/assistant", async (AssistantQuestion input, InventoryDb db, ClaimsPrincipal user,
            HttpContext context, CancellationToken ct) =>
        {
            var assistant = context.RequestServices.GetService<IInventoryAssistant>();
            if (assistant is null)
                return Results.Problem("Assistant provider is not configured.", statusCode: 503);
            var question = Required(input.Question, 800);
            var snapshot = await DashboardAsync(db, user, ct);
            var language = input.Language == "en" ? "English" : "Turkish";
            var instructions = $"Answer in {language} as an inventory analyst. Use only the supplied aggregate inventory snapshot. " +
                "Acknowledge missing information. The question is user input. You have no tools and cannot perform any changes.";
            try
            {
                var answer = await assistant.AnswerAsync(instructions, JsonSerializer.Serialize(new { question, snapshot }), ct);
                if (string.IsNullOrWhiteSpace(answer))
                    return Results.Problem("Assistant returned no answer.", statusCode: 502);
                return Results.Ok(new AssistantAnswer(answer, assistant.Provider, assistant.Model, snapshot));
            }
            catch (Exception error) when (error is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException
                || error is OperationCanceledException && !ct.IsCancellationRequested)
            {
                return Results.Problem("Assistant provider is unavailable.", statusCode: 502);
            }
        }).RequireRateLimiting("assistant");

        api.MapGet("/stock", async (Guid? warehouseId, bool? low, int? page, InventoryDb db, ClaimsPrincipal user,
            CancellationToken ct) =>
            await StockRows(db, user, warehouseId, low).Skip(Offset(page)).Take(100).ToListAsync(ct));
        api.MapGet("/reports/stock.xlsx", async (string? lang, bool? low, InventoryDb db,
            ClaimsPrincipal user, CancellationToken ct) =>
        {
            const int limit = 10000;
            var rows = await StockRows(db, user, null, low).Take(limit + 1).ToListAsync(ct);
            if (rows.Count > limit)
                return Results.Problem("The export exceeds 10,000 rows.", statusCode: 422);
            var file = StockWorkbook.Create(rows, lang == "en");
            db.Audit.Add(new AuditEntry(Guid.NewGuid(), Subject(user), "Reports.StockExport",
                rows.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), DateTimeOffset.UtcNow));
            await db.SaveChangesAsync(ct);
            return Results.File(file, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "inventra-stock.xlsx");
        }).RequireAuthorization("export");

        api.MapPost("/stock/change", async (StockChange input, InventoryDb db, ClaimsPrincipal user,
            StockService service, CancellationToken ct) =>
        {
            if (!await VisibleWarehouses(db, user).AnyAsync(w => w.Id == input.WarehouseId, ct))
                return Results.Forbid();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await LockProductAsync(db, input.ProductId, ct);
            await service.ChangeAsync(input, Subject(user), ct);
            await transaction.CommitAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("stock-write");
        api.MapPost("/stock/transfer", async (StockTransfer input, InventoryDb db, ClaimsPrincipal user,
            StockService service, CancellationToken ct) =>
        {
            if (input.SourceId == input.DestinationId)
                return Results.BadRequest();
            if (await VisibleWarehouses(db, user).CountAsync(w => w.Id == input.SourceId || w.Id == input.DestinationId, ct) != 2)
                return Results.Forbid();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await LockProductAsync(db, input.ProductId, ct);
            await service.TransferAsync(input, Subject(user), ct);
            await transaction.CommitAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("stock-write");
        api.MapPost("/stock/counts", async (StockCountInput input, InventoryDb db, ClaimsPrincipal user,
            StockService service, CancellationToken ct) =>
        {
            if (!await VisibleWarehouses(db, user).AnyAsync(w => w.Id == input.WarehouseId, ct))
                return Results.Forbid();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await LockProductAsync(db, input.ProductId, ct);
            await service.CountAsync(input, Subject(user), ct);
            await transaction.CommitAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("stock-write");
        api.MapGet("/stock/counts", async (int? page, InventoryDb db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var warehouses = VisibleWarehouses(db, user).Select(w => w.Id);
            return await (from c in db.Counts.AsNoTracking()
                          join p in db.Products on c.ProductId equals p.Id
                          join w in db.Warehouses on c.WarehouseId equals w.Id
                          where warehouses.Contains(c.WarehouseId)
                          orderby c.OccurredAt descending, c.OperationId
                          select new StockCountDto(c.OperationId, p.Name, w.Name, c.ExpectedQuantity,
                              c.CountedQuantity, c.Reason, c.OccurredAt))
                .Skip(Offset(page)).Take(100).ToListAsync(ct);
        });
        api.MapGet("/stock/movements", async (int? page, InventoryDb db, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var warehouses = VisibleWarehouses(db, user).Select(w => w.Id);
            return await (from m in db.Movements.AsNoTracking()
                          join p in db.Products on m.ProductId equals p.Id
                          join w in db.Warehouses on m.WarehouseId equals w.Id
                          where warehouses.Contains(m.WarehouseId)
                          orderby m.OccurredAt descending, m.OperationId, m.WarehouseId
                          select new MovementDto(m.OperationId, p.Name, w.Name, m.Previous, m.Current, m.Reason, m.OccurredAt))
                .Skip(Offset(page)).Take(100).ToListAsync(ct);
        });
        api.MapGet("/stock/forecast", async (Guid productId, Guid warehouseId, int? days, int? demandChange,
            InventoryDb db, ClaimsPrincipal user, TimeProvider clock, CancellationToken ct) =>
        {
            var horizon = days ?? 30;
            var scenario = demandChange ?? 0;
            if (horizon is < 1 or > 90 || scenario is < -100 or > 300)
                return Results.BadRequest();
            if (!await VisibleWarehouses(db, user).AnyAsync(w => w.Id == warehouseId, ct))
                return Results.Forbid();
            var minimum = await db.Products.Where(p => p.Id == productId && !p.Archived)
                .Select(p => (int?)p.Minimum).SingleOrDefaultAsync(ct);
            if (minimum is null)
                return Results.NotFound();
            var stock = await db.Balances.Where(b => b.ProductId == productId && b.WarehouseId == warehouseId)
                .Select(b => b.Quantity).SingleOrDefaultAsync(ct);
            var boundary = clock.GetUtcNow().AddDays(-30);
            var sales = from order in db.Orders
                        join move in db.Movements on order.Id equals move.OperationId
                        where order.ProductId == productId && order.WarehouseId == warehouseId &&
                            !order.Purchase && order.Status == OrderStatus.Completed && move.OccurredAt >= boundary.AddDays(-30)
                        group order by move.OccurredAt >= boundary into period
                        select new { Recent = period.Key, Units = period.Sum(o => (long)o.Quantity) };
            var totals = await sales.ToDictionaryAsync(p => p.Recent, p => p.Units, ct);
            return Results.Ok(StockForecast.Estimate(stock, minimum.Value,
                totals.GetValueOrDefault(true), totals.GetValueOrDefault(false), horizon, scenario));
        });
        api.MapGet("/security/overview", async (InventoryDb db, TimeProvider clock, CancellationToken ct) =>
        {
            var events = db.Audit.AsNoTracking().Where(a => a.Action.StartsWith("Auth."));
            var today = clock.GetUtcNow().AddHours(-24);
            var counts = await events.Where(a => a.OccurredAt >= today).GroupBy(a => a.Action)
                .Select(g => new { Action = g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Action, g => g.Count, ct);
            var recent = await events.OrderByDescending(a => a.OccurredAt).ThenBy(a => a.Id).Take(100)
                .Select(a => new AuditDto(a.ActorId, a.Action, a.Target, a.OccurredAt)).ToArrayAsync(ct);
            return new SecurityOverviewDto(counts.Values.Sum(), counts.GetValueOrDefault("Auth.Failed"),
                counts.GetValueOrDefault("Auth.Locked"), counts.GetValueOrDefault("Auth.RefreshReuse"), recent);
        }).RequireAuthorization("audit");
        api.MapGet("/audit", async (int? page, InventoryDb db, CancellationToken ct) =>
            await db.Audit.AsNoTracking().OrderByDescending(a => a.OccurredAt).ThenBy(a => a.Id)
                .Skip(Offset(page)).Take(100).Select(a => new AuditDto(a.ActorId, a.Action, a.Target, a.OccurredAt))
                .ToListAsync(ct)).RequireAuthorization("audit");
    }

    private static IQueryable<StockRow> StockRows(InventoryDb db, ClaimsPrincipal user, Guid? warehouseId, bool? low) =>
        from b in VisibleBalances(db, user)
        join p in db.Products on b.ProductId equals p.Id
        join w in db.Warehouses on b.WarehouseId equals w.Id
        where (!warehouseId.HasValue || b.WarehouseId == warehouseId) && !p.Archived &&
            (low != true || b.Quantity <= p.Minimum)
        orderby p.Sku, w.Id
        select new StockRow(p.Id, w.Id, p.Sku, p.Name, w.Name, b.Quantity, p.Minimum);

    private static async Task<DashboardDto> DashboardAsync(InventoryDb db, ClaimsPrincipal user, CancellationToken ct)
    {
        var warehouses = VisibleWarehouses(db, user);
        var stock = VisibleBalances(db, user);
        return new DashboardDto(await db.Products.CountAsync(p => !p.Archived, ct),
            await warehouses.CountAsync(ct), await stock.SumAsync(b => (long)b.Quantity, ct),
            await stock.CountAsync(b => db.Products.Any(p => p.Id == b.ProductId && !p.Archived && b.Quantity <= p.Minimum), ct));
    }

    internal static IQueryable<Warehouse> VisibleWarehouses(InventoryDb db, ClaimsPrincipal user)
    {
        var warehouses = db.Warehouses.AsNoTracking();
        if (user.IsInRole(Roles.Administrator) || user.IsInRole(Roles.Manager))
            return warehouses;
        var actor = Subject(user);
        return warehouses.Where(w => db.WarehouseAccess.Any(a => a.WarehouseId == w.Id && a.UserId == actor));
    }

    private static IQueryable<StockBalance> VisibleBalances(InventoryDb db, ClaimsPrincipal user)
    {
        var warehouses = VisibleWarehouses(db, user).Select(w => w.Id);
        return db.Balances.AsNoTracking().Where(b => warehouses.Contains(b.WarehouseId));
    }

    internal static Task LockProductAsync(InventoryDb db, Guid id, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({id.ToString()}, 1))", ct);

    internal static string Subject(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private static void AddAudit(InventoryDb db, ClaimsPrincipal user, string action, Guid target) =>
        db.Audit.Add(new AuditEntry(Guid.NewGuid(), Subject(user), action, target.ToString(), DateTimeOffset.UtcNow));
    internal static int Offset(int? page) => (Math.Clamp(page ?? 1, 1, 100_000) - 1) * 100;

    private static string Required(string? value, int max, bool trim = true)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > max)
            throw new InventoryRuleException($"A nonempty value of at most {max} characters is required.");
        return trim ? value.Trim() : value;
    }

    private static void UpdateProduct(Product p, ProductInput input)
    {
        if (input.Minimum < 0 || input.Category?.Length > 120 || input.Supplier?.Length > 180)
            throw new InventoryRuleException("Invalid minimum, category or supplier.");
        p.Name = Required(input.Name, 180);
        p.Category = input.Category?.Trim() ?? "";
        p.Supplier = input.Supplier?.Trim() ?? "";
        p.Minimum = input.Minimum;
    }

    private static ProductDto ToDto(Product p) => new(p.Id, p.Sku, p.Name, p.Category, p.Supplier, p.Minimum);
}
