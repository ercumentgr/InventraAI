using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using InventraAI.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace InventraAI.TestSupport;

public sealed class PostgresFixture : WebApplicationFactory<Program>
{
    public const string AdminEmail = "suite@example.test";
    public string AdminPassword { get; } = "Suite!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(18));
    private readonly string connection = Environment.GetEnvironmentVariable("INVENTRA_TEST_DB")
        ?? throw new InvalidOperationException("Set INVENTRA_TEST_DB to a PostgreSQL connection with CREATEDB.");
    private readonly string database = "inventra_test_" + Guid.NewGuid().ToString("N");
    private bool created;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        using var admin = new NpgsqlConnection(connection);
        admin.Open();
        using var ddl = new NpgsqlCommand($"CREATE DATABASE {database}", admin);
        ddl.ExecuteNonQuery();
        created = true;
        var isolated = new NpgsqlConnectionStringBuilder(connection) { Database = database, Pooling = false };
        builder.UseSetting("ConnectionStrings:Inventory", isolated.ConnectionString);
        builder.UseSetting("Jwt:Key", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        builder.UseSetting("Database:Migrate", "true");
        builder.UseSetting("Bootstrap:Email", AdminEmail);
        builder.UseSetting("Bootstrap:Password", AdminPassword);
    }

    public async Task<TokenPair> LoginAsync(HttpClient client, string? login = null, string? password = null)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login",
            new SignInRequest(login ?? AdminEmail, password ?? AdminPassword));
        response.EnsureSuccessStatusCode();
        var pair = (await response.Content.ReadFromJsonAsync<TokenPair>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pair.AccessToken);
        return pair;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (!created)
            return;
        await using var admin = new NpgsqlConnection(connection);
        await admin.OpenAsync();
        await using var ddl = new NpgsqlCommand($"DROP DATABASE IF EXISTS {database} WITH (FORCE)", admin);
        await ddl.ExecuteNonQueryAsync();
        created = false;
    }
}
