namespace InventraAI.Domain;

public enum OrderStatus { Pending, Approved, Completed, Cancelled }

public sealed class InventoryOrder
{
    public Guid Id { get; init; }
    public Guid ProductId { get; init; }
    public Guid WarehouseId { get; init; }
    public bool Purchase { get; init; }
    public required string Partner { get; init; }
    public int Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public OrderStatus Status { get; private set; }

    public bool CanClose => Status is OrderStatus.Pending or OrderStatus.Approved;

    public bool Approve()
    {
        if (Status != OrderStatus.Pending)
            return false;
        Status = OrderStatus.Approved;
        return true;
    }

    public bool Cancel()
    {
        if (!CanClose)
            return false;
        Status = OrderStatus.Cancelled;
        return true;
    }

    public bool Complete()
    {
        if (Status != OrderStatus.Approved)
            return false;
        Status = OrderStatus.Completed;
        return true;
    }
}
