using MongoDB.Bson;
using MongoDB.Driver;

namespace Football.Mongo.Api;

internal static class LeagueReports
{
    private sealed class Row(ObjectId id, string name)
    {
        public ObjectId Id { get; } = id;
        public string Name { get; } = name;
        public int Played { get; set; }
        public int Won { get; set; }
        public int Drawn { get; set; }
        public int Lost { get; set; }
        public int GoalsFor { get; set; }
        public int GoalsAgainst { get; set; }
        public int Points => Won * 3 + Drawn;
        public int Difference => GoalsFor - GoalsAgainst;
    }

    public static void Map(WebApplication app, IMongoDatabase db)
    {
        app.MapGet("/api/v1/leagues/{leagueId}/standings", async (string leagueId) =>
        {
            if (!ObjectId.TryParse(leagueId, out var lid)) return Bad();
            var league = await db.GetCollection<BsonDocument>("leagues").Find(new BsonDocument("_id", lid)).FirstOrDefaultAsync();
            if (league is null) return Missing();
            var ids = league["teams"].AsBsonArray.Select(v => v.AsObjectId).ToArray();
            var teams = await db.GetCollection<BsonDocument>("teams").Find(Builders<BsonDocument>.Filter.In("_id", ids)).ToListAsync();
            var rows = teams.ToDictionary(d => d["_id"].AsObjectId, d => new Row(d["_id"].AsObjectId, d["name"].AsString));
            var matches = await FinishedMatches(db, lid);
            foreach (var match in matches)
            {
                if (!rows.TryGetValue(match["id_host"].AsObjectId, out var home) ||
                    !rows.TryGetValue(match["id_guest"].AsObjectId, out var away)) continue;
                var (hs, gs) = Score(match);
                home.Played++; away.Played++;
                home.GoalsFor += hs; home.GoalsAgainst += gs;
                away.GoalsFor += gs; away.GoalsAgainst += hs;
                if (hs > gs) { home.Won++; away.Lost++; }
                else if (hs < gs) { away.Won++; home.Lost++; }
                else { home.Drawn++; away.Drawn++; }
            }
            var ordered = rows.Values.OrderByDescending(r => r.Points).ThenByDescending(r => r.Difference)
                .ThenByDescending(r => r.GoalsFor).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Id).ToArray();
            var items = ordered.Select((r, i) => new
            {
                position = Array.FindIndex(ordered, x => x.Points == r.Points && x.Difference == r.Difference && x.GoalsFor == r.GoalsFor) + 1,
                teamId = r.Id.ToString(), teamName = r.Name, played = r.Played, won = r.Won, drawn = r.Drawn,
                lost = r.Lost, goalsFor = r.GoalsFor, goalsAgainst = r.GoalsAgainst, goalDifference = r.Difference, points = r.Points
            });
            return Results.Ok(new { items });
        });
        app.MapGet("/api/v1/leagues/{leagueId}/top-scorers", async (string leagueId) =>
        {
            if (!ObjectId.TryParse(leagueId, out var lid)) return Bad();
            if (!await db.GetCollection<BsonDocument>("leagues").Find(new BsonDocument("_id", lid)).AnyAsync()) return Missing();
            var matches = await FinishedMatches(db, lid);
            var goals = matches.SelectMany(m => m["incident"].AsBsonArray.Select(v => v.AsBsonDocument))
                .Where(e => e["type"].AsString is "gol" or "karny")
                .GroupBy(e => e["id_player"].AsObjectId)
                .Select(g => (Id: g.Key, Goals: g.Count())).OrderByDescending(x => x.Goals).ThenBy(x => x.Id).ToArray();
            var items = goals.Select(g => new { playerId = g.Id.ToString(), goals = g.Goals,
                position = Array.FindIndex(goals, x => x.Goals == g.Goals) + 1 });
            return Results.Ok(new { items });
        });
    }

    private static async Task<List<BsonDocument>> FinishedMatches(IMongoDatabase db, ObjectId leagueId) =>
        await db.GetCollection<BsonDocument>("matches").Find(new BsonDocument { { "id_league", leagueId }, { "status", "zakończony" } }).ToListAsync();

    private static (int Home, int Away) Score(BsonDocument match)
    {
        int home = 0, away = 0;
        var host = match["id_host"].AsObjectId;
        foreach (var item in match["incident"].AsBsonArray)
        {
            var e = item.AsBsonDocument;
            var type = e["type"].AsString;
            if (type is not ("gol" or "karny" or "samobój")) continue;
            bool homeGoal = e["id_team"].AsObjectId == host;
            if (type == "samobój") homeGoal = !homeGoal;
            if (homeGoal) home++; else away++;
        }
        return (home, away);
    }

    private static IResult Bad() => Results.Json(new { code = "validation_error", message = "Nieprawidłowy identyfikator.", errors = new { } }, statusCode: 400);
    private static IResult Missing() => Results.Json(new { code = "not_found", message = "Nie znaleziono ligi.", errors = new { } }, statusCode: 404);
}
