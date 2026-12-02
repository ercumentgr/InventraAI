using InventraAI.Application;
using InventraAI.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace InventraAI.Infrastructure;

public sealed class InventoryDb(DbContextOptions<InventoryDb> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<InventoryOrder> Orders => Set<InventoryOrder>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<StockBalance> Balances => Set<StockBalance>();
    public DbSet<StockMovement> Movements => Set<StockMovement>();
    public DbSet<StockCount> Counts => Set<StockCount>();
    public DbSet<StockOperation> Operations => Set<StockOperation>();
    public DbSet<WarehouseAccess> WarehouseAccess => Set<WarehouseAccess>();
    public DbSet<AuditEntry> Audit => Set<AuditEntry>();
    public DbSet<RefreshSession> Sessions => Set<RefreshSession>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<InventoryOrder>(order =>
        {
            order.Property(o => o.Partner).HasMaxLength(160);
            order.Property(o => o.UnitPrice).HasPrecision(14, 2);
            order.HasOne<Product>().WithMany().HasForeignKey(o => o.ProductId);
            order.HasOne<Warehouse>().WithMany().HasForeignKey(o => o.WarehouseId);
            order.HasIndex(o => new { o.WarehouseId, o.CreatedAt });
            order.ToTable(t => t.HasCheckConstraint("CK_Orders_Amounts", "\"Quantity\" > 0 AND \"UnitPrice\" > 0"));
        });
        model.Entity<Product>().HasIndex(p => p.Sku).IsUnique();
        model.Entity<Warehouse>().HasIndex(w => w.Name).IsUnique();
        model.Entity<StockBalance>(e =>
        {
            e.HasKey(b => new { b.ProductId, b.WarehouseId });
            e.Property(b => b.Version).IsConcurrencyToken();
            e.HasOne<Product>().WithMany().HasForeignKey(b => b.ProductId);
            e.HasOne<Warehouse>().WithMany().HasForeignKey(b => b.WarehouseId);
            e.ToTable(t => t.HasCheckConstraint("CK_Balance_NonNegative", "\"Quantity\" >= 0"));
        });
        model.Entity<StockMovement>(e =>
        {
            e.HasKey(m => new { m.OperationId, m.WarehouseId });
            e.HasOne<StockOperation>().WithMany().HasForeignKey(m => m.OperationId);
            e.HasIndex(m => new { m.WarehouseId, m.OccurredAt });
            e.HasOne<Product>().WithMany().HasForeignKey(m => m.ProductId);
            e.HasOne<Warehouse>().WithMany().HasForeignKey(m => m.WarehouseId);
        });
        model.Entity<StockCount>(e =>
        {
            e.HasKey(c => c.OperationId);
            e.HasOne<StockOperation>().WithOne().HasForeignKey<StockCount>(c => c.OperationId);
            e.HasOne<Product>().WithMany().HasForeignKey(c => c.ProductId);
            e.HasOne<Warehouse>().WithMany().HasForeignKey(c => c.WarehouseId);
            e.HasIndex(c => new { c.WarehouseId, c.OccurredAt });
        });
        model.Entity<WarehouseAccess>(e =>
        {
            e.HasKey(g => new { g.UserId, g.WarehouseId });
            e.HasOne<IdentityUser>().WithMany().HasForeignKey(g => g.UserId);
            e.HasOne<Warehouse>().WithMany().HasForeignKey(g => g.WarehouseId);
        });
        model.Entity<RefreshSession>(e =>
        {
            e.Property(s => s.Used).IsConcurrencyToken();
            e.HasIndex(s => s.FamilyId);
            e.HasOne<IdentityUser>().WithMany().HasForeignKey(s => s.UserId);
        });
    }
}

public sealed record WarehouseAccess(string UserId, Guid WarehouseId);
public sealed record StockOperation(Guid Id);

public sealed class RefreshSession
{
    public required string Id { get; init; }
    public required string UserId { get; init; }
    public required Guid FamilyId { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
    public bool Used { get; set; }
    public bool Revoked { get; set; }
}

public sealed class EfStockStore(InventoryDb db) : IStockStore
{
    public async Task<StockBalance> LoadAsync(Guid productId, Guid warehouseId, CancellationToken ct)
    {
        var balance = await db.Balances.FindAsync([productId, warehouseId], ct);
        if (balance is not null)
            return balance;
        balance = new StockBalance { ProductId = productId, WarehouseId = warehouseId };
        db.Balances.Add(balance);
        return balance;
    }

    public Task<bool> IsActiveProductAsync(Guid productId, CancellationToken ct) =>
        db.Products.AnyAsync(p => p.Id == productId && !p.Archived, ct);

    public void Append(StockMovement movement)
    {
        TrackOperation(movement.OperationId);
        db.Movements.Add(movement);
        db.Audit.Add(new AuditEntry(Guid.NewGuid(), movement.ActorId, "Stock.Changed",
            movement.WarehouseId.ToString(), movement.OccurredAt));
    }

    public void Append(StockCount count)
    {
        TrackOperation(count.OperationId);
        db.Counts.Add(count);
        db.Audit.Add(new AuditEntry(Guid.NewGuid(), count.ActorId, "Stock.Counted",
            count.WarehouseId.ToString(), count.OccurredAt));
    }

    private void TrackOperation(Guid id)
    {
        if (db.Operations.Local.FindEntry(id) is null)
            db.Operations.Add(new StockOperation(id));
    }

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
