using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using InventraAI.Contracts;
using InventraAI.TestSupport;

namespace InventraAI.SecurityTests;

public sealed class AuthorizationTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task StockRequiresAuthentication()
    {
        using var client = fixture.CreateClient();
        using var response = await client.GetAsync("/api/stock");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task WarehouseEmployeeCannotSeeOrModifyUngrantedWarehouse()
    {
        using var admin = fixture.CreateClient();
        await fixture.LoginAsync(admin);
        using var warehouseResponse = await admin.PostAsJsonAsync("/api/warehouses", new WarehouseInput("Restricted Depot"));
        warehouseResponse.EnsureSuccessStatusCode();
        var warehouse = (await warehouseResponse.Content.ReadFromJsonAsync<WarehouseDto>())!;
        var input = new UserInput("operator", "operator@example.test", fixture.AdminPassword, "Warehouse Employee");
        using var createUser = await admin.PostAsJsonAsync("/api/users", input);
        createUser.EnsureSuccessStatusCode();
        var employee = (await createUser.Content.ReadFromJsonAsync<UserDto>())!;
        using var client = fixture.CreateClient();
        await fixture.LoginAsync(client, input.Login, input.Password);
        Assert.Empty((await client.GetFromJsonAsync<WarehouseDto[]>("/api/warehouses"))!);
        using var response = await client.PostAsJsonAsync("/api/stock/change",
            new StockChange(Guid.NewGuid(), Guid.NewGuid(), warehouse.Id, 10, "Request"));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var forecast = await client.GetAsync($"/api/stock/forecast?productId={Guid.NewGuid()}&warehouseId={warehouse.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, forecast.StatusCode);
        using var security = await client.GetAsync("/api/security/overview");
        Assert.Equal(HttpStatusCode.Forbidden, security.StatusCode);
        using var orders = await client.GetAsync("/api/orders");
        Assert.Equal(HttpStatusCode.Forbidden, orders.StatusCode);
        using var report = await client.GetAsync("/api/reports/stock.xlsx");
        Assert.Equal(HttpStatusCode.Forbidden, report.StatusCode);
        using var otherPolicy = await client.GetAsync("/api/audit");
        Assert.Equal(HttpStatusCode.Forbidden, otherPolicy.StatusCode);
        using var grant = await admin.PostAsJsonAsync("/api/users/warehouse-access", new WarehouseGrant(employee.Id, warehouse.Id));
        grant.EnsureSuccessStatusCode();
        Assert.Equal(warehouse.Id, Assert.Single((await client.GetFromJsonAsync<WarehouseDto[]>("/api/warehouses"))!).Id);
    }

    [Fact]
    public async Task ReusingRefreshTokenRevokesTheRotatedSession()
    {
        using var client = fixture.CreateClient();
        var original = await fixture.LoginAsync(client);
        using var rotated = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(original.RefreshToken));
        rotated.EnsureSuccessStatusCode();
        var successor = (await rotated.Content.ReadFromJsonAsync<TokenPair>())!;
        using var reuse = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(original.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        using var auditor = fixture.CreateClient();
        await fixture.LoginAsync(auditor);
        var overview = await auditor.GetFromJsonAsync<SecurityOverviewDto>("/api/security/overview");
        Assert.NotNull(overview);
        Assert.True(overview.RefreshReuse >= 1);
        Assert.Contains(overview.Recent, e => e.Action == "Auth.RefreshReuse");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", successor.AccessToken);
        using var protectedResource = await client.GetAsync("/api/stock");
        Assert.Equal(HttpStatusCode.Unauthorized, protectedResource.StatusCode);
    }
}
