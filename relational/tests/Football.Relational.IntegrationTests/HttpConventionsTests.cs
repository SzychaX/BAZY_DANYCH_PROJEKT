using System.Net;
using System.Text.Json;

namespace Football.Relational.IntegrationTests;

/// <summary>Konwencje HTTP i JSON z kontraktu v1: statusy, Location, format błędów, listy.</summary>
[Collection(ApiCollection.Name)]
public sealed class HttpConventionsTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();
    private TestData Data => new(_client, factory);

    [Fact]
    public async Task Info_identifies_relational_database()
    {
        var response = await _client.ApiGet("/api/v1/info");
        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.Equal("relational", response.Body.GetProperty("database").GetString());
        Assert.Equal("v1", response.Body.GetProperty("apiVersion").GetString());
    }

    [Fact]
    public async Task Country_crud_follows_http_conventions()
    {
        var iso = factory.NextIsoCode();
        var created = await _client.ApiPost("/api/v1/countries", new { name = "  Testowo  ", isoCode = iso.ToLowerInvariant() });
        Assert.Equal(HttpStatusCode.Created, created.Status);
        Assert.Equal($"/api/v1/countries/{created.Id}", created.Location);
        Assert.Equal("Testowo", created.Body.GetProperty("name").GetString()); // obcięte białe znaki
        Assert.Equal(iso, created.Body.GetProperty("isoCode").GetString());     // wielkie litery
        Assert.Equal(JsonValueKind.String, created.Body.GetProperty("id").ValueKind);

        var updated = await _client.ApiPut($"/api/v1/countries/{created.Id}", new { name = "Nowa nazwa", isoCode = iso });
        Assert.Equal(HttpStatusCode.OK, updated.Status);
        Assert.Equal("Nowa nazwa", (await _client.ApiGet(created.Location!)).Body.GetProperty("name").GetString());

        var deleted = await _client.ApiDelete(created.Location!);
        Assert.Equal(HttpStatusCode.NoContent, deleted.Status);
        Assert.Equal(JsonValueKind.Undefined, deleted.Body.ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.ApiGet(created.Location!)).Status);
    }

    [Fact]
    public async Task Missing_field_is_reported_for_that_field()
    {
        var response = await _client.ApiPost("/api/v1/countries", new { name = "Bez kodu" });
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Equal("validation_error", response.ErrorCode);
        Assert.True(response.HasFieldError("isoCode"));
    }

    [Fact]
    public async Task Unknown_field_is_rejected()
    {
        var response = await _client.ApiPost("/api/v1/countries", new { name = "X", isoCode = factory.NextIsoCode(), extra = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.True(response.HasFieldError("extra"));
    }

    [Fact]
    public async Task Business_validation_lists_all_invalid_fields()
    {
        var response = await _client.ApiPost("/api/v1/teams",
            new { name = "   ", city = "Miasto", foundedYear = 1700, countryId = "abc", homeStadiumId = (string?)null });
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.True(response.HasFieldError("name"));
        Assert.True(response.HasFieldError("foundedYear"));
        Assert.True(response.HasFieldError("countryId"));
    }

    [Fact]
    public async Task Null_fields_are_present_in_responses()
    {
        var country = await Data.CountryAsync();
        var team = await _client.ApiGet($"/api/v1/teams/{await Data.TeamAsync(country)}");
        Assert.Equal(JsonValueKind.Null, team.Body.GetProperty("homeStadiumId").ValueKind);
    }

    [Fact]
    public async Task Unknown_endpoint_and_unknown_id_return_404_in_contract_format()
    {
        var endpoint = await _client.ApiGet("/api/v1/does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, endpoint.Status);
        Assert.Equal("not_found", endpoint.ErrorCode);

        var opaque = await _client.ApiGet("/api/v1/teams/not-a-number");
        Assert.Equal(HttpStatusCode.NotFound, opaque.Status);
        Assert.Equal(JsonValueKind.Object, opaque.Body.GetProperty("errors").ValueKind);
    }

    [Fact]
    public async Task List_is_searchable_sortable_and_paged()
    {
        var country = await Data.CountryAsync();
        var marker = Guid.NewGuid().ToString("N")[..8];
        foreach (var name in new[] { "Alfa", "Gamma", "Beta" })
            await Data.TeamAsync(country, $"{name} {marker}");

        var page = await _client.ApiGet($"/api/v1/teams?search={marker.ToUpperInvariant()}&sort=name&direction=desc&page=1&pageSize=2");
        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Equal(3, page.Body.GetProperty("total").GetInt32());
        Assert.Equal(2, page.Body.GetProperty("pageSize").GetInt32());
        var names = page.Body.GetProperty("items").EnumerateArray().Select(t => t.GetProperty("name").GetString()).ToList();
        Assert.Equal([$"Gamma {marker}", $"Beta {marker}"], names);

        var filtered = await _client.ApiGet($"/api/v1/teams?countryId={country}");
        Assert.Equal(3, filtered.Body.GetProperty("total").GetInt32());

        var empty = await _client.ApiGet("/api/v1/teams?search=zzz-nothing-zzz");
        Assert.Equal(0, empty.Body.GetProperty("total").GetInt32());
        Assert.Equal(0, empty.Body.GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    [InlineData("sort=capacity")]
    [InlineData("direction=up")]
    [InlineData("countryId=abc")]
    public async Task Invalid_list_parameters_return_400(string query)
    {
        var response = await _client.ApiGet($"/api/v1/teams?{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Equal("validation_error", response.ErrorCode);
    }
}
