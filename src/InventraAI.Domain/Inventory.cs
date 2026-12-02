namespace InventraAI.Domain;

public sealed class Product
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Sku { get; init; }
    public required string Name { get; set; }
    public string Category { get; set; } = "";
    public string Supplier { get; set; } = "";
    public int Minimum { get; set; }
    public bool Archived { get; set; }
}

public sealed class Warehouse
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; init; }
}

public sealed class StockBalance
{
    public Guid ProductId { get; init; }
    public Guid WarehouseId { get; init; }
    public int Quantity { get; private set; }
    public Guid Version { get; private set; } = Guid.NewGuid();

    public int Apply(int change)
    {
        var next = (long)Quantity + change;
        if (change == 0 || next is < 0 or > int.MaxValue)
            throw new InventoryRuleException("Stock change is zero or exceeds the available range.");
        var previous = Quantity;
        Quantity = (int)next;
        Version = Guid.NewGuid();
        return previous;
    }
}

public sealed class InventoryRuleException(string message) : Exception(message);

public sealed record StockMovement(Guid OperationId, Guid ProductId, Guid WarehouseId, string ActorId,
    int Previous, int Current, string Reason, DateTimeOffset OccurredAt);

public sealed record AuditEntry(Guid Id, string ActorId, string Action, string Target,
    DateTimeOffset OccurredAt);

public sealed record StockCount(Guid OperationId, Guid ProductId, Guid WarehouseId, string ActorId,
    int ExpectedQuantity, int CountedQuantity, string Reason, DateTimeOffset OccurredAt);
