using System.Net;
using Football.Relational.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Football.Relational.IntegrationTests;

/// <summary>Reguły powiązań: 400 dla nieistniejących powiązań, 409 dla konfliktów i usuwania używanych rekordów.</summary>
[Collection(ApiCollection.Name)]
public sealed class IntegrityTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();
    private TestData Data => new(_client, factory);

    [Fact]
    public async Task Reference_to_missing_record_returns_400_for_field()
    {
        var response = await _client.ApiPost("/api/v1/teams",
            new { name = "Sieroty", city = "X", foundedYear = 1950, countryId = "999999", homeStadiumId = (string?)null });
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.True(response.HasFieldError("countryId"));
    }

    [Fact]
    public async Task Deleting_record_in_use_returns_409()
    {
        var country = await Data.CountryAsync();
        await Data.TeamAsync(country);
        var response = await _client.ApiDelete($"/api/v1/countries/{country}");
        Assert.Equal(HttpStatusCode.Conflict, response.Status);
        Assert.Equal("in_use", response.ErrorCode);
    }

    [Fact]
    public async Task Duplicate_iso_code_returns_409()
    {
        var iso = factory.NextIsoCode();
        await Data.CreateAsync("/countries", new { name = "A", isoCode = iso });
        var response = await _client.ApiPost("/api/v1/countries", new { name = "B", isoCode = iso });
        Assert.Equal(HttpStatusCode.Conflict, response.Status);
        Assert.True(response.HasFieldError("isoCode"));
    }

    [Fact]
    public async Task Overlapping_contracts_are_rejected_and_adjacent_ones_accepted()
    {
        var country = await Data.CountryAsync();
        var team = await Data.TeamAsync(country);
        var player = await Data.PlayerAsync(country);
        await Data.ContractAsync(player, team, "2024-01-01", "2024-12-31");

        var overlapping = await _client.ApiPost($"/api/v1/players/{player}/contracts", new
        {
            teamId = team, position = "forward", startDate = "2024-12-31", endDate = (string?)null,
            shirtNumber = 9, salary = "1000.00", currency = "PLN",
        });
        Assert.Equal(HttpStatusCode.Conflict, overlapping.Status);
        Assert.Equal("contract_overlap", overlapping.ErrorCode);

        var adjacent = await _client.ApiPost($"/api/v1/players/{player}/contracts", new
        {
            teamId = team, position = "forward", startDate = "2025-01-01", endDate = (string?)null,
            shirtNumber = 9, salary = "1000.00", currency = "PLN",
        });
        Assert.Equal(HttpStatusCode.Created, adjacent.Status);
        Assert.Equal("1000.00", adjacent.Body.GetProperty("salary").GetString());
    }

    [Fact]
    public async Task Database_itself_rejects_overlapping_contracts()
    {
        var country = await Data.CountryAsync();
        var team = long.Parse(await Data.TeamAsync(country));
        var player = long.Parse(await Data.PlayerAsync(country));
        await using var db = factory.CreateDbContext();
        db.Contracts.Add(new PlayerContract { PlayerId = player, TeamId = team, PositionCode = "other", StartDate = new(2020, 1, 1) });
        db.Contracts.Add(new PlayerContract { PlayerId = player, TeamId = team, PositionCode = "other", StartDate = new(2021, 1, 1) });

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ExclusionViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Fact]
    public async Task Amount_and_currency_must_be_given_together()
    {
        var country = await Data.CountryAsync();
        var player = await Data.PlayerAsync(country);
        var response = await _client.ApiPost($"/api/v1/players/{player}/transfers", new
        {
            fromTeamId = await Data.TeamAsync(country), toTeamId = await Data.TeamAsync(country),
            transferDate = "2025-01-01", amount = "100.00", currency = (string?)null,
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.True(response.HasFieldError("currency"));
    }

    [Fact]
    public async Task Match_requires_round_and_teams_from_the_same_league_edition()
    {
        var country = await Data.CountryAsync();
        var stadium = await Data.StadiumAsync(country);
        var (host, guest, outsider) = (await Data.TeamAsync(country), await Data.TeamAsync(country), await Data.TeamAsync(country));
        var (league, _) = await Data.LeagueAsync(country, host, guest);
        var (_, foreignRound) = await Data.LeagueAsync(country, host, guest);

        var wrongRound = await _client.ApiPost("/api/v1/matches", Data.Match(league, foreignRound, stadium, host, guest));
        Assert.Equal(HttpStatusCode.BadRequest, wrongRound.Status);
        Assert.True(wrongRound.HasFieldError("roundId"));

        var round = (await _client.ApiGet($"/api/v1/leagues/{league}/rounds")).Body
            .GetProperty("items")[0].GetProperty("id").GetString()!;
        var notParticipant = await _client.ApiPost("/api/v1/matches", Data.Match(league, round, stadium, host, outsider));
        Assert.Equal(HttpStatusCode.BadRequest, notParticipant.Status);
        Assert.True(notParticipant.HasFieldError("guestTeamId"));
    }

    [Fact]
    public async Task League_participant_and_round_with_matches_cannot_be_removed()
    {
        var country = await Data.CountryAsync();
        var stadium = await Data.StadiumAsync(country);
        var (host, guest) = (await Data.TeamAsync(country), await Data.TeamAsync(country));
        var (league, round) = await Data.LeagueAsync(country, host, guest);
        await Data.CreateAsync("/matches", Data.Match(league, round, stadium, host, guest));

        Assert.Equal(HttpStatusCode.Conflict, (await _client.ApiDelete($"/api/v1/leagues/{league}/teams/{host}")).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.ApiDelete($"/api/v1/leagues/{league}/rounds/{round}")).Status);
    }
}
