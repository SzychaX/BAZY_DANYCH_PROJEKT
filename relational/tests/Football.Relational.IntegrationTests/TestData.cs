using System.Net;

namespace Football.Relational.IntegrationTests;

/// <summary>Tworzy dane przez API, tak jak robiłby to klient. Każdy test dostaje własne rekordy.</summary>
public sealed class TestData(HttpClient client, ApiFactory factory)
{
    public const string Api = "/api/v1";

    public async Task<string> CreateAsync(string path, object body)
    {
        var response = await client.ApiPost($"{Api}{path}", body);
        Assert.True(response.Status == HttpStatusCode.Created, $"POST {path}: {(int)response.Status} {response.Body}");
        return response.Id;
    }

    public Task<string> CountryAsync() =>
        CreateAsync("/countries", new { name = ApiFactory.UniqueName("Kraj"), isoCode = factory.NextIsoCode() });

    public Task<string> TeamAsync(string countryId, string? name = null) =>
        CreateAsync("/teams", new
        {
            name = name ?? ApiFactory.UniqueName("Drużyna"), city = "Miasto", foundedYear = 1920, countryId, homeStadiumId = (string?)null,
        });

    public Task<string> StadiumAsync(string countryId) =>
        CreateAsync("/stadiums", new { name = ApiFactory.UniqueName("Stadion"), city = "Miasto", capacity = 10000, countryId });

    public Task<string> PlayerAsync(string countryId, string lastName = "Testowy") =>
        CreateAsync("/players", new { firstName = "Jan", lastName, birthDate = "2000-01-01", countryId });

    public Task<string> ContractAsync(string playerId, string teamId, string start = "2020-01-01", string? end = null) =>
        CreateAsync($"/players/{playerId}/contracts", new
        {
            teamId, position = "forward", startDate = start, endDate = end, shirtNumber = (int?)null,
            salary = (string?)null, currency = (string?)null,
        });

    /// <summary>Edycja ligi z kolejką i podanymi uczestnikami.</summary>
    public async Task<(string LeagueId, string RoundId)> LeagueAsync(string countryId, params string[] teamIds)
    {
        var competition = await CreateAsync("/competitions", new { name = ApiFactory.UniqueName("Liga"), countryId, tier = 1 });
        var season = await CreateAsync("/seasons", new { name = "2026/27", startDate = "2026-07-01", endDate = "2027-06-30" });
        var league = await CreateAsync("/leagues", new { competitionId = competition, seasonId = season, name = "Edycja" });
        foreach (var team in teamIds) await CreateAsync($"/leagues/{league}/teams", new { teamId = team });
        var round = await CreateAsync($"/leagues/{league}/rounds", new { number = 1 });
        return (league, round);
    }

    public object Match(string leagueId, string roundId, string stadiumId, string host, string guest, string status = "scheduled") =>
        new
        {
            leagueId, roundId, stadiumId, hostTeamId = host, guestTeamId = guest,
            refereeIds = Array.Empty<string>(), gameDate = "2026-08-01T18:00:00Z", status,
        };
}
