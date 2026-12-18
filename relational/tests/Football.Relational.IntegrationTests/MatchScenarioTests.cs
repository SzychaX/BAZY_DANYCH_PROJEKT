using System.Net;
using System.Text.Json;

namespace Football.Relational.IntegrationTests;

/// <summary>Pełny mecz: skład, końce połów, zdarzenia i zmiany → wynik, tabela, strzelcy i minuty.</summary>
[Collection(ApiCollection.Name)]
public sealed class MatchScenarioTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();
    private TestData Data => new(_client, factory);

    [Fact]
    public async Task Finished_match_drives_result_standings_scorers_and_statistics()
    {
        var country = await Data.CountryAsync();
        var stadium = await Data.StadiumAsync(country);
        var (teamA, teamB, teamC) = (await Data.TeamAsync(country, "A"), await Data.TeamAsync(country, "B"), await Data.TeamAsync(country, "C"));
        var (a1, a2, a3, b1) = (await Data.PlayerAsync(country, "A1"), await Data.PlayerAsync(country, "A2"),
            await Data.PlayerAsync(country, "A3"), await Data.PlayerAsync(country, "B1"));
        foreach (var (player, team) in new[] { (a1, teamA), (a2, teamA), (a3, teamA), (b1, teamB) })
            await Data.ContractAsync(player, team);
        var (league, round) = await Data.LeagueAsync(country, teamA, teamB, teamC);
        var match = await Data.CreateAsync("/matches", Data.Match(league, round, stadium, teamA, teamB, "in_progress"));
        var m = $"/api/v1/matches/{match}";

        await Expect(HttpStatusCode.OK, _client.ApiPut($"{m}/lineup", new
        {
            items = new[]
            {
                new { teamId = teamA, playerId = a1, starting = true },
                new { teamId = teamA, playerId = a2, starting = true },
                new { teamId = teamA, playerId = a3, starting = false },
                new { teamId = teamB, playerId = b1, starting = true },
            },
        }));
        await Expect(HttpStatusCode.OK, _client.ApiPut($"{m}/period-ends", new
        {
            items = new[] { new { period = 1, time = new { minute = 45, added = 2 } }, new { period = 2, time = new { minute = 90, added = 3 } } },
        }));

        await Event("goal", teamA, a1, a2, 1, 10, 1);
        await Event("own_goal", teamB, b1, null, 2, 50, 2);       // zaliczona drużynie A
        await Event("penalty_goal", teamB, b1, null, 2, 60, 3);
        await Expect(HttpStatusCode.Created, _client.ApiPost($"{m}/substitutions", new
        {
            teamId = teamA, playerOutId = a2, playerInId = a3, period = 2, time = new { minute = 70, added = 0 }, sequence = 4,
        }));
        await Event("red_card", teamB, b1, null, 2, 80, 5);

        var result = (await _client.ApiGet(m)).Body.GetProperty("result");
        Assert.Equal(2, result.GetProperty("hostScore").GetInt32());
        Assert.Equal(1, result.GetProperty("guestScore").GetInt32());

        // Mecz w trakcie nie wchodzi do tabeli, ale wszyscy uczestnicy są w niej od początku.
        var before = await Standings(league);
        Assert.Equal(3, before.Count);
        Assert.All(before, row => Assert.Equal(0, row.GetProperty("played").GetInt32()));
        Assert.All(before, row => Assert.Equal(1, row.GetProperty("position").GetInt32()));

        await Expect(HttpStatusCode.OK, _client.ApiPut(m, Data.Match(league, round, stadium, teamA, teamB, "finished")));

        var table = await Standings(league);
        Assert.Equal(teamA, table[0].GetProperty("teamId").GetString());
        Assert.Equal(3, table[0].GetProperty("points").GetInt32());
        Assert.Equal(1, table[0].GetProperty("goalDifference").GetInt32());
        var teamCRow = table.Single(r => r.GetProperty("teamId").GetString() == teamC);
        Assert.Equal(0, teamCRow.GetProperty("played").GetInt32());
        Assert.Equal(2, teamCRow.GetProperty("position").GetInt32()); // 0 pkt, ale bilans 0 lepszy niż -1 drużyny B

        var scorers = (await _client.ApiGet($"/api/v1/leagues/{league}/top-scorers")).Body.GetProperty("items")
            .EnumerateArray().ToDictionary(s => s.GetProperty("playerId").GetString()!, s => s.GetProperty("goals").GetInt32());
        Assert.Equal(new Dictionary<string, int> { [a1] = 1, [b1] = 1 }, scorers); // bez samobójczej

        var a2Stats = await Statistics(a2, league);
        Assert.Equal(1, a2Stats.GetProperty("appearances").GetInt32());
        Assert.Equal(72, a2Stats.GetProperty("minutes").GetInt32());   // 45+2, potem 46.–70.
        Assert.Equal(1, a2Stats.GetProperty("assists").GetInt32());

        Assert.Equal(23, (await Statistics(a3, league)).GetProperty("minutes").GetInt32()); // od 72 do 95
        var b1Stats = await Statistics(b1, league);
        Assert.Equal(82, b1Stats.GetProperty("minutes").GetInt32());  // wykluczony w 80. minucie
        Assert.Equal(1, b1Stats.GetProperty("goals").GetInt32());
        Assert.Equal(1, b1Stats.GetProperty("redCards").GetInt32());

        // Szczegóły meczu chronią go przed usunięciem i przed zmianą drużyn.
        Assert.Equal(HttpStatusCode.Conflict, (await _client.ApiDelete(m)).Status);
        var changed = await _client.ApiPut(m, Data.Match(league, round, stadium, teamA, teamC, "finished"));
        Assert.Equal(HttpStatusCode.Conflict, changed.Status);
        Assert.Equal("match_has_details", changed.ErrorCode);

        async Task Event(string type, string team, string player, string? assist, int period, int minute, int sequence) =>
            await Expect(HttpStatusCode.Created, _client.ApiPost($"{m}/events", new
            {
                type, teamId = team, playerId = player, assistPlayerId = assist, period,
                time = new { minute, added = 0 }, sequence, description = "",
            }));
    }

    [Fact]
    public async Task Event_rules_are_enforced()
    {
        var country = await Data.CountryAsync();
        var stadium = await Data.StadiumAsync(country);
        var (host, guest, other) = (await Data.TeamAsync(country), await Data.TeamAsync(country), await Data.TeamAsync(country));
        var player = await Data.PlayerAsync(country);
        await Data.ContractAsync(player, host);
        var stranger = await Data.PlayerAsync(country);
        await Data.ContractAsync(stranger, other);
        var (league, round) = await Data.LeagueAsync(country, host, guest);
        var m = $"/api/v1/matches/{await Data.CreateAsync("/matches", Data.Match(league, round, stadium, host, guest))}";
        await Expect(HttpStatusCode.OK, _client.ApiPut($"{m}/period-ends", new { items = new[] { new { period = 1, time = new { minute = 45, added = 1 } } } }));

        object Goal(string team, string who, int minute, int added, int sequence, string? assist = null) => new
        {
            type = "goal", teamId = team, playerId = who, assistPlayerId = assist, period = 1,
            time = new { minute, added }, sequence, description = "",
        };

        Assert.True((await _client.ApiPost($"{m}/events", Goal(other, player, 10, 0, 1))).HasFieldError("teamId"));
        Assert.True((await _client.ApiPost($"{m}/events", Goal(host, stranger, 10, 0, 1))).HasFieldError("playerId"));
        Assert.True((await _client.ApiPost($"{m}/events", Goal(host, player, 30, 2, 1))).HasFieldError("time")); // doliczony poza 45.
        Assert.True((await _client.ApiPost($"{m}/events", Goal(host, player, 45, 2, 1))).HasFieldError("time")); // po końcu połowy
        await Expect(HttpStatusCode.Created, _client.ApiPost($"{m}/events", Goal(host, player, 45, 1, 1)));
        var duplicate = await _client.ApiPost($"{m}/events", Goal(host, player, 20, 0, 1));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.Status);
        Assert.True(duplicate.HasFieldError("sequence"));

        var shorter = await _client.ApiPut($"{m}/period-ends", new { items = new[] { new { period = 1, time = new { minute = 45, added = 0 } } } });
        Assert.Equal(HttpStatusCode.BadRequest, shorter.Status); // zapisane zdarzenie w 45+1
    }

    private async Task<List<JsonElement>> Standings(string league) =>
        [.. (await _client.ApiGet($"/api/v1/leagues/{league}/standings")).Body.GetProperty("items").EnumerateArray()];

    private async Task<JsonElement> Statistics(string player, string league) =>
        (await _client.ApiGet($"/api/v1/players/{player}/statistics?leagueId={league}")).Body;

    private static async Task Expect(HttpStatusCode expected, Task<ApiResponse> call)
    {
        var response = await call;
        Assert.True(response.Status == expected, $"Oczekiwano {(int)expected}, otrzymano {(int)response.Status}: {response.Body}");
    }
}
