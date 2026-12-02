using InventraAI.Contracts;
using InventraAI.Domain;

namespace InventraAI.Application;

public interface IStockStore
{
    Task<StockBalance> LoadAsync(Guid productId, Guid warehouseId, CancellationToken ct);
    Task<bool> IsActiveProductAsync(Guid productId, CancellationToken ct);
    void Append(StockMovement movement);
    void Append(StockCount count);
    Task SaveAsync(CancellationToken ct);
}

public sealed class StockService(IStockStore store, TimeProvider time)
{
    public async Task ChangeAsync(StockChange input, string actor, CancellationToken ct)
    {
        Validate(input.OperationId, input.ProductId, input.Reason);
        if (!await store.IsActiveProductAsync(input.ProductId, ct))
            throw new InventoryRuleException("Product is unavailable.");
        var balance = await store.LoadAsync(input.ProductId, input.WarehouseId, ct);
        Apply(balance, input.OperationId, actor, input.Change, input.Reason.Trim());
        await store.SaveAsync(ct);
    }

    public async Task TransferAsync(StockTransfer input, string actor, CancellationToken ct)
    {
        Validate(input.OperationId, input.ProductId, input.Reason);
        if (input.SourceId == input.DestinationId || input.Quantity <= 0)
            throw new InventoryRuleException("Select different warehouses and a positive quantity.");
        if (!await store.IsActiveProductAsync(input.ProductId, ct))
            throw new InventoryRuleException("Product is unavailable.");
        var source = await store.LoadAsync(input.ProductId, input.SourceId, ct);
        var destination = await store.LoadAsync(input.ProductId, input.DestinationId, ct);
        Apply(source, input.OperationId, actor, -input.Quantity, input.Reason.Trim());
        Apply(destination, input.OperationId, actor, input.Quantity, input.Reason.Trim());
        await store.SaveAsync(ct);
    }

    public async Task CountAsync(StockCountInput input, string actor, CancellationToken ct)
    {
        Validate(input.OperationId, input.ProductId, input.Reason);
        if (input.ExpectedQuantity < 0 || input.CountedQuantity < 0)
            throw new InventoryRuleException("Count quantities must be nonnegative.");
        if (!await store.IsActiveProductAsync(input.ProductId, ct))
            throw new InventoryRuleException("Product is unavailable.");

        var balance = await store.LoadAsync(input.ProductId, input.WarehouseId, ct);
        if (balance.Quantity != input.ExpectedQuantity)
            throw new StockCountConflictException();

        var reason = input.Reason.Trim();
        var delta = input.CountedQuantity - input.ExpectedQuantity;
        if (delta != 0)
            Apply(balance, input.OperationId, actor, delta, reason);
        store.Append(new StockCount(input.OperationId, input.ProductId, input.WarehouseId,
            actor, input.ExpectedQuantity, input.CountedQuantity, reason, time.GetUtcNow()));
        await store.SaveAsync(ct);
    }

    private static void Validate(Guid operationId, Guid productId, string? reason)
    {
        if (operationId == Guid.Empty || productId == Guid.Empty || string.IsNullOrWhiteSpace(reason) || reason.Length > 300)
            throw new InventoryRuleException("Operation ID, product and a reason up to 300 characters are required.");
    }

    private void Apply(StockBalance balance, Guid operationId, string actor, int change, string reason)
    {
        var previous = balance.Apply(change);
        store.Append(new StockMovement(operationId, balance.ProductId, balance.WarehouseId, actor,
            previous, balance.Quantity, reason, time.GetUtcNow()));
    }
}

public sealed class StockCountConflictException : Exception;
