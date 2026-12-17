using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Football.Relational.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.PostgreSql;

namespace Football.Relational.IntegrationTests;

/// <summary>API na prawdziwym PostgreSQL 16 w kontenerze, ze schematem z migracji (bez danych przykładowych).</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:16").Build();
    private int _uniqueCounter;

    public async Task InitializeAsync()
    {
        await _database.StartAsync();
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FootballDbContext>();
        await DatabaseInitializer.MigrateAsync(db, seedDemoData: false, NullLogger.Instance);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Football", _database.GetConnectionString());
    }

    /// <summary>Unikalny dwuliterowy kod kraju dla izolacji testów korzystających ze wspólnej bazy.</summary>
    public string NextIsoCode()
    {
        var n = Interlocked.Increment(ref _uniqueCounter);
        return $"{(char)('A' + n / 26 % 26)}{(char)('A' + n % 26)}";
    }

    public static string UniqueName(string prefix) => $"{prefix} {Guid.NewGuid():N}"[..(prefix.Length + 9)];

    public FootballDbContext CreateDbContext() =>
        Services.CreateScope().ServiceProvider.GetRequiredService<FootballDbContext>();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}

public sealed record ApiResponse(HttpStatusCode Status, JsonElement Body, HttpResponseMessage Raw)
{
    public string? Location => Raw.Headers.Location?.ToString();
    public string Id => Body.GetProperty("id").GetString()!;
    public string ErrorCode => Body.GetProperty("code").GetString()!;
    public bool HasFieldError(string field) => Body.GetProperty("errors").TryGetProperty(field, out _);
}

public static class HttpClientExtensions
{
    public static Task<ApiResponse> ApiGet(this HttpClient client, string url) =>
        SendAsync(client, HttpMethod.Get, url, null);

    public static Task<ApiResponse> ApiPost(this HttpClient client, string url, object body) =>
        SendAsync(client, HttpMethod.Post, url, body);

    public static Task<ApiResponse> ApiPut(this HttpClient client, string url, object body) =>
        SendAsync(client, HttpMethod.Put, url, body);

    public static Task<ApiResponse> ApiDelete(this HttpClient client, string url) =>
        SendAsync(client, HttpMethod.Delete, url, null);

    public static async Task<ApiResponse> SendAsync(HttpClient client, HttpMethod method, string url, object? body)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is string raw) request.Content = new StringContent(raw, System.Text.Encoding.UTF8, "application/json");
        else if (body is not null) request.Content = JsonContent.Create(body);
        var response = await client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        var json = string.IsNullOrEmpty(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
        return new ApiResponse(response.StatusCode, json, response);
    }
}
