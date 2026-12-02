using System.Security.Claims;
using InventraAI.Application;
using InventraAI.Contracts;
using InventraAI.Domain;
using InventraAI.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static InventoryEndpoints;

internal static class OrderEndpoints
{
    public static void MapOrders(this WebApplication app)
    {
        var orders = app.MapGroup("/api/orders").RequireAuthorization("catalog");
        orders.MapGet("/", async (int? page, InventoryDb db, ClaimsPrincipal actor, CancellationToken ct) =>
        {
            var scope = VisibleWarehouses(db, actor);
            return await (from order in db.Orders.AsNoTracking()
                          join product in db.Products on order.ProductId equals product.Id
                          join warehouse in scope on order.WarehouseId equals warehouse.Id
                          orderby order.CreatedAt descending, order.Id
                          select new OrderDto(order.Id, product.Name, warehouse.Name, order.Purchase, order.Partner,
                              order.Quantity, order.Quantity * order.UnitPrice, order.Status.ToString(), order.CreatedAt))
                .Skip(Offset(page)).Take(100).ToListAsync(ct);
        });
        orders.MapPost("/", async (OrderInput input, InventoryDb db, ClaimsPrincipal actor, CancellationToken ct) =>
        {
            if (input.Id == Guid.Empty || string.IsNullOrWhiteSpace(input.Partner) || input.Partner.Length > 160 ||
                input.Quantity <= 0 || input.UnitPrice <= 0m || input.UnitPrice > 999999999999.99m ||
                decimal.Round(input.UnitPrice, 2) != input.UnitPrice)
                return Results.BadRequest();
            if (!await VisibleWarehouses(db, actor).AnyAsync(w => w.Id == input.WarehouseId, ct))
                return Results.Forbid();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await LockProductAsync(db, input.ProductId, ct);
            if (!await db.Products.AnyAsync(p => p.Id == input.ProductId && !p.Archived, ct))
                return Results.BadRequest();

            var order = new InventoryOrder
            {
                Id = input.Id, ProductId = input.ProductId, WarehouseId = input.WarehouseId, Purchase = input.Purchase,
                Partner = input.Partner.Trim(), Quantity = input.Quantity, UnitPrice = input.UnitPrice,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.Orders.Add(order);
            Audit(db, actor, order, "Created");
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.NoContent();
        });
        orders.MapPost("/{id:guid}/approve", (Guid id, InventoryDb db, ClaimsPrincipal actor, StockService stock, CancellationToken ct) =>
            UpdateAsync(id, db, actor, stock, "Approved", o => o.Approve(), ct));
        orders.MapPost("/{id:guid}/cancel", (Guid id, InventoryDb db, ClaimsPrincipal actor, StockService stock, CancellationToken ct) =>
            UpdateAsync(id, db, actor, stock, "Cancelled", o => o.Cancel(), ct));
        orders.MapPost("/{id:guid}/complete", (Guid id, InventoryDb db, ClaimsPrincipal actor, StockService stock, CancellationToken ct) =>
            UpdateAsync(id, db, actor, stock, "Completed", o => o.Complete(), ct));
    }

    private static async Task<IResult> UpdateAsync(Guid id, InventoryDb db, ClaimsPrincipal actor, StockService stock,
        string action, Func<InventoryOrder, bool> transition, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({id.ToString()}, 12))", ct);
        var order = await db.Orders.FindAsync([id], ct);
        if (order is null || !await VisibleWarehouses(db, actor).AnyAsync(w => w.Id == order.WarehouseId, ct))
            return Results.NotFound();
        if (order.Status.ToString() == action)
            return Results.NoContent();
        if (!transition(order))
            return Results.Conflict();

        Audit(db, actor, order, action);
        if (order.Status == OrderStatus.Completed)
        {
            await LockProductAsync(db, order.ProductId, ct);
            await stock.ChangeAsync(new StockChange(order.Id, order.ProductId, order.WarehouseId,
                order.Purchase ? order.Quantity : -order.Quantity, $"Order {order.Id:N}"), Subject(actor), ct);
        }
        else
            await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Results.NoContent();
    }

    private static void Audit(InventoryDb db, ClaimsPrincipal actor, InventoryOrder order, string action) =>
        db.Audit.Add(new AuditEntry(Guid.NewGuid(), Subject(actor), $"Orders.{action}", order.Id.ToString(), DateTimeOffset.UtcNow));
}
