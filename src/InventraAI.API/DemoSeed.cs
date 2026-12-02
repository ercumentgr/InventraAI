using InventraAI.Domain;
using InventraAI.Infrastructure;
using Microsoft.EntityFrameworkCore;

internal static class DemoSeed
{
    public static async Task RunAsync(InventoryDb db, TimeProvider time)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(829176224437)");
        if (await db.Products.AnyAsync(p => p.Sku == "DEMO-001"))
            return;

        var warehouses = new[] { "İstanbul Merkez", "Ankara Dağıtım", "İzmir Sevkiyat", "Bursa Yedek Parça", "Adana Bölge" }
            .Select(name => new Warehouse { Name = name }).ToArray();
        string[] categories = ["Rulman", "Fan", "Sensör", "Kablo", "Vana", "Sigorta", "Conta", "Röle",
            "Güç kaynağı", "Ölçüm probu", "Filtre", "Pompa", "Bağlantı elemanı", "Adaptör", "İkaz lambası"];
        string[] supplierRegions = ["Marmara", "Anadolu", "Ege", "Akdeniz", "İç Ege"];
        string[] supplierSpecialties = ["Teknik", "Endüstri", "Otomasyon", "Mekanik"];
        var products = Enumerable.Range(0, 300).Select(i => new Product
        {
            Sku = $"DEMO-{i + 1:D3}", Name = $"{categories[i % categories.Length]} / Seri {i / categories.Length + 1:D2}",
            Category = categories[i % categories.Length],
            Supplier = $"{supplierRegions[(i % 20) / 4]} {supplierSpecialties[i % 4]}",
            Minimum = 8 + i % 7
        }).ToArray();
        db.Warehouses.AddRange(warehouses);
        db.Products.AddRange(products);
        var start = time.GetUtcNow().AddDays(-179);
        for (var i = 0; i < products.Length; i++)
        {
            for (var j = 0; j < warehouses.Length; j++)
            {
                var balance = new StockBalance { ProductId = products[i].Id, WarehouseId = warehouses[j].Id };
                db.Balances.Add(balance);
                var day = (i * 5 + j) % 179;
                var quantity = 2 + (i * 13 + j * 17) % 90;
                AddMovement(db, balance, quantity, start.AddDays(day), "Demo açılış bakiyesi");
                if (i % 8 == 0)
                    AddMovement(db, balance, -Math.Max(1, quantity - i % 6), start.AddDays(day + 1), "Demo sevkiyat");
            }
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private static void AddMovement(InventoryDb db, StockBalance balance, int change, DateTimeOffset occurred, string reason)
    {
        var id = Guid.NewGuid();
        var prior = balance.Apply(change);
        db.Operations.Add(new StockOperation(id));
        db.Movements.Add(new StockMovement(id, balance.ProductId, balance.WarehouseId, "demo-seed", prior,
            balance.Quantity, reason, occurred));
        db.Audit.Add(new AuditEntry(Guid.NewGuid(), "demo-seed", "Stock.Changed", balance.WarehouseId.ToString(), occurred));
    }
}
