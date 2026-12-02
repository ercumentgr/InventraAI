using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using InventraAI.Contracts;
using InventraAI.TestSupport;

namespace InventraAI.IntegrationTests;

public sealed class StockApiTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task TransferIsAtomicAndRejectsDuplicateOperation()
    {
        using var client = fixture.CreateClient();
        await fixture.LoginAsync(client);
        var product = await CreateProductAsync(client);
        var source = await CreateWarehouseAsync(client);
        var destination = await CreateWarehouseAsync(client);
        using var receipt = await client.PostAsJsonAsync("/api/stock/change",
            new StockChange(Guid.NewGuid(), product.Id, source.Id, 10, "Receipt"));
        Assert.Equal(HttpStatusCode.NoContent, receipt.StatusCode);

        var transfer = new StockTransfer(Guid.NewGuid(), product.Id, source.Id, destination.Id, 4, "Transfer");
        using var first = await client.PostAsJsonAsync("/api/stock/transfer", transfer);
        using var duplicate = await client.PostAsJsonAsync("/api/stock/transfer", transfer);
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var balances = (await client.GetFromJsonAsync<StockRow[]>("/api/stock"))!;
        Assert.Equal(6, balances.Single(s => s.ProductId == product.Id && s.WarehouseId == source.Id).Quantity);
        Assert.Equal(4, balances.Single(s => s.ProductId == product.Id && s.WarehouseId == destination.Id).Quantity);
    }

    [Fact]
    public async Task ConcurrentWithdrawalsCannotOversell()
    {
        using var client = fixture.CreateClient();
        await fixture.LoginAsync(client);
        var product = await CreateProductAsync(client);
        var warehouse = await CreateWarehouseAsync(client);
        using var receipt = await client.PostAsJsonAsync("/api/stock/change",
            new StockChange(Guid.NewGuid(), product.Id, warehouse.Id, 10, "Receipt"));
        receipt.EnsureSuccessStatusCode();

        var requests = Enumerable.Range(0, 2).Select(_ => client.PostAsJsonAsync("/api/stock/change",
            new StockChange(Guid.NewGuid(), product.Id, warehouse.Id, -7, "Dispatch")));
        var responses = await Task.WhenAll(requests);
        try
        {
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.NoContent);
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.BadRequest);
        }
        finally { foreach (var response in responses) response.Dispose(); }
        var balances = (await client.GetFromJsonAsync<StockRow[]>("/api/stock"))!;
        Assert.Equal(3, balances.Single(s => s.ProductId == product.Id && s.WarehouseId == warehouse.Id).Quantity);
    }

    [Fact]
    public async Task CountRejectsStaleBalanceAndCorrectsCurrentBalance()
    {
        using var client = fixture.CreateClient();
        await fixture.LoginAsync(client);
        var product = await CreateProductAsync(client);
        var warehouse = await CreateWarehouseAsync(client);
        using var receipt = await client.PostAsJsonAsync("/api/stock/change",
            new StockChange(Guid.NewGuid(), product.Id, warehouse.Id, 10, "Receipt"));
        receipt.EnsureSuccessStatusCode();

        var count = new StockCountInput(Guid.NewGuid(), product.Id, warehouse.Id, 8, 7, "Physical count");
        using var stale = await client.PostAsJsonAsync("/api/stock/counts", count);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var reconciled = await client.PostAsJsonAsync("/api/stock/counts", count with { ExpectedQuantity = 10 });
        Assert.Equal(HttpStatusCode.NoContent, reconciled.StatusCode);
        var rows = (await client.GetFromJsonAsync<StockRow[]>("/api/stock"))!;
        Assert.Equal(7, rows.Single(r => r.ProductId == product.Id && r.WarehouseId == warehouse.Id).Quantity);
        var history = (await client.GetFromJsonAsync<StockCountDto[]>("/api/stock/counts"))!;
        Assert.Equal(7, history.Single(c => c.OperationId == count.OperationId).CountedQuantity);
    }

    [Fact]
    public async Task StockExportReturnsAnExcelWorkbookAndRecordsAudit()
    {
        using var client = fixture.CreateClient();
        await fixture.LoginAsync(client);
        var product = await CreateProductAsync(client);
        var warehouse = await CreateWarehouseAsync(client);
        using var receipt = await client.PostAsJsonAsync("/api/stock/change",
            new StockChange(Guid.NewGuid(), product.Id, warehouse.Id, 7, "Receipt"));
        receipt.EnsureSuccessStatusCode();

        using var response = await client.GetAsync("/api/reports/stock.xlsx?lang=en");
        response.EnsureSuccessStatusCode();
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            response.Content.Headers.ContentType?.MediaType);
        using var workbook = new ZipArchive(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
        Assert.NotNull(workbook.GetEntry("xl/worksheets/sheet1.xml"));
        using var sharedStrings = new StreamReader(workbook.GetEntry("xl/sharedStrings.xml")!.Open());
        Assert.Contains(product.Sku, await sharedStrings.ReadToEndAsync());
        var audit = (await client.GetFromJsonAsync<AuditDto[]>("/api/audit"))!;
        Assert.Contains(audit, a => a.Action == "Reports.StockExport");
    }

    [Fact]
    public async Task DisabledAssistantReturnsAnExplicitUnavailableResponse()
    {
        using var client = fixture.CreateClient();
        await fixture.LoginAsync(client);
        Assert.False(await client.GetFromJsonAsync<bool>("/api/assistant/status"));
        using var response = await client.PostAsJsonAsync("/api/assistant",
            new AssistantQuestion("How many units are in stock?", "en"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task PurchaseAndSalePostStockOnlyAfterApproval()
    {
        using var client = fixture.CreateClient();
        await fixture.LoginAsync(client);
        var product = await CreateProductAsync(client);
        var warehouse = await CreateWarehouseAsync(client);
        var purchase = new OrderInput(Guid.NewGuid(), product.Id, warehouse.Id, true, "Supplier test", 12, 15.50m);
        await SubmitOrderAsync(client, purchase);
        using var archive = await client.DeleteAsync($"/api/products/{product.Id}");
        Assert.Equal(HttpStatusCode.Conflict, archive.StatusCode);
        using var unapproved = await client.PostAsync($"/api/orders/{purchase.Id}/complete", null);
        Assert.Equal(HttpStatusCode.Conflict, unapproved.StatusCode);
        await ChangeOrderAsync(client, purchase.Id, "approve");
        await ChangeOrderAsync(client, purchase.Id, "complete");
        await ChangeOrderAsync(client, purchase.Id, "complete");

        var sale = new OrderInput(Guid.NewGuid(), product.Id, warehouse.Id, false, "Customer test", 5, 20m);
        await SubmitOrderAsync(client, sale);
        await ChangeOrderAsync(client, sale.Id, "approve");
        await ChangeOrderAsync(client, sale.Id, "complete");

        var oversized = sale with { Id = Guid.NewGuid(), Quantity = 8 };
        await SubmitOrderAsync(client, oversized);
        await ChangeOrderAsync(client, oversized.Id, "approve");
        using var insufficient = await client.PostAsync($"/api/orders/{oversized.Id}/complete", null);
        Assert.Equal(HttpStatusCode.BadRequest, insufficient.StatusCode);
        using var ordersResponse = await client.GetAsync("/api/orders");
        ordersResponse.EnsureSuccessStatusCode();
        var orders = (await ordersResponse.Content.ReadFromJsonAsync<OrderDto[]>())!;
        var listedPurchase = Assert.Single(orders, x => x.Id == purchase.Id);
        Assert.Equal(186m, listedPurchase.Total);
        Assert.Equal("Completed", listedPurchase.Status);
        Assert.Equal("Approved", Assert.Single(orders, x => x.Id == oversized.Id).Status);
        var balances = (await client.GetFromJsonAsync<StockRow[]>("/api/stock"))!;
        Assert.Equal(7, Assert.Single(balances, b => b.ProductId == product.Id && b.WarehouseId == warehouse.Id).Quantity);
        var forecast = await client.GetFromJsonAsync<ForecastDto>(
            $"/api/stock/forecast?productId={product.Id}&warehouseId={warehouse.Id}&days=30&demandChange=100");
        Assert.NotNull(forecast);
        Assert.Equal(5, forecast.RecentSales);
        Assert.Equal(7m, forecast.ExpectedUnits);
        Assert.Equal(7, forecast.Stock);
    }

    private static async Task SubmitOrderAsync(HttpClient client, OrderInput input)
    {
        using var response = await client.PostAsJsonAsync("/api/orders", input);
        Assert.True(response.StatusCode == HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static async Task ChangeOrderAsync(HttpClient client, Guid id, string action)
    {
        using var response = await client.PostAsync($"/api/orders/{id}/{action}", null);
        Assert.True(response.StatusCode == HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static async Task<ProductDto> CreateProductAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/products",
            new ProductInput(Guid.NewGuid().ToString("N"), "Compact motor", "Parts", "Supplier", 4));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ProductDto>())!;
    }

    private static async Task<WarehouseDto> CreateWarehouseAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/warehouses", new WarehouseInput(Guid.NewGuid().ToString()));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WarehouseDto>())!;
    }
}
