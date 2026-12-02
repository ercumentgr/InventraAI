namespace InventraAI.Contracts;

public sealed record SignInRequest(string Login, string Password);
public sealed record RefreshRequest(string RefreshToken);
public sealed record TokenPair(string AccessToken, string RefreshToken);
public sealed record ProductInput(string Sku, string Name, string Category, string Supplier, int Minimum);
public sealed record ProductDto(Guid Id, string Sku, string Name, string Category, string Supplier, int Minimum);
public sealed record WarehouseInput(string Name);
public sealed record WarehouseDto(Guid Id, string Name);
public sealed record StockRow(Guid ProductId, Guid WarehouseId, string Sku, string Product,
    string Warehouse, int Quantity, int Minimum);
public sealed record StockChange(Guid OperationId, Guid ProductId, Guid WarehouseId, int Change, string Reason);
public sealed record StockTransfer(Guid OperationId, Guid ProductId, Guid SourceId, Guid DestinationId,
    int Quantity, string Reason);
public sealed record DashboardDto(int Products, int Warehouses, long Units, int LowStock);
public sealed record WarehouseGrant(string UserId, Guid WarehouseId);
public sealed record UserInput(string Login, string Email, string Password, string Role);
public sealed record UserDto(string Id, string Login, string Email);
public sealed record SessionProfile(string Login, bool CanEditCatalog, bool CanEditStock, bool IsAdmin, bool CanExport, bool CanReadAudit, bool IsDemo);
public sealed record AssistantQuestion(string Question, string Language);
public sealed record AssistantAnswer(string Text, string Provider, string Model, DashboardDto Snapshot);
public sealed record MovementDto(Guid OperationId, string Product, string Warehouse, int Previous,
    int Current, string Reason, DateTimeOffset OccurredAt);
public sealed record AuditDto(string ActorId, string Action, string Target, DateTimeOffset OccurredAt);
public sealed record StockCountInput(Guid OperationId, Guid ProductId, Guid WarehouseId,
    int ExpectedQuantity, int CountedQuantity, string Reason);
public sealed record StockCountDto(Guid OperationId, string Product, string Warehouse, int ExpectedQuantity,
    int CountedQuantity, string Reason, DateTimeOffset OccurredAt);
public sealed record OrderInput(Guid Id, Guid ProductId, Guid WarehouseId, bool Purchase, string Partner, int Quantity, decimal UnitPrice);
public sealed record OrderDto(Guid Id, string Product, string Warehouse, bool Purchase, string Partner, int Quantity,
    decimal Total, string Status, DateTimeOffset CreatedAt);
public sealed record ForecastDto(int HorizonDays, int Stock, long RecentSales, long PreviousSales,
    decimal ExpectedUnits, int? DaysUntilEmpty, long SuggestedUnits, bool HasSalesHistory);
public sealed record SecurityOverviewDto(int EventsToday, int FailedLogins, int Lockouts, int RefreshReuse, AuditDto[] Recent);
