using MongoDB.Bson;
using MongoDB.Driver;

namespace Football.Mongo.Api;

internal static class PlayerStatistics
{
    public static void Map(WebApplication app, IMongoDatabase db)
    {
        app.MapGet("/api/v1/players/{playerId}/statistics", async (HttpRequest req, string playerId) =>
        {
            if (!ObjectId.TryParse(playerId, out var pid)) return Bad();
            ObjectId? leagueId = null, teamId = null;
            if (req.Query.TryGetValue("leagueId", out var lid))
            { if (!ObjectId.TryParse(lid, out var id)) return Bad(); leagueId = id; }
            if (req.Query.TryGetValue("teamId", out var tid))
            { if (!ObjectId.TryParse(tid, out var id)) return Bad(); teamId = id; }
            if (!await db.GetCollection<BsonDocument>("players").Find(new BsonDocument("_id", pid)).AnyAsync()) return Missing();
            var filter = new BsonDocument("status", "zakończony");
            if (leagueId is not null) filter["id_league"] = leagueId.Value;
            var matches = await db.GetCollection<BsonDocument>("matches").Find(filter).ToListAsync();
            int appearances = 0, minutes = 0, goals = 0, assists = 0, yellow = 0, red = 0;
            foreach (var m in matches)
            {
                var events = m["incident"].AsBsonArray.Select(x => x.AsBsonDocument)
                    .Where(e => teamId is null || e["id_team"].AsObjectId == teamId.Value).ToArray();
                foreach (var e in events)
                {
                    if (e["id_player"].AsObjectId == pid)
                    {
                        if (e["type"].AsString is "gol" or "karny") goals++;
                        if (e["type"] == "żółta") yellow++;
                        if (e["type"] == "czerwona") red++;
                    }
                    if (!e["id_assist"].IsBsonNull && e["id_assist"].AsObjectId == pid) assists++;
                }
                var lineup = m["lineup"].AsBsonArray.Select(x => x.AsBsonDocument)
                    .FirstOrDefault(x => x["id_player"].AsObjectId == pid && (teamId is null || x["id_team"].AsObjectId == teamId.Value));
                if (lineup is null) continue;
                var subs = m["substitutions"].AsBsonArray.Select(x => x.AsBsonDocument).ToArray();
                var entering = subs.FirstOrDefault(x => x["id_player_in"].AsObjectId == pid);
                if (!lineup["starting"].AsBoolean && entering is null) continue;
                int firstAdded = m["period_ends"].AsBsonArray.Select(x => x.AsBsonDocument)
                    .FirstOrDefault(x => x["period"].AsInt32 == 1)?["time"]["added"].AsInt32 ?? 0;
                int secondAdded = m["period_ends"].AsBsonArray.Select(x => x.AsBsonDocument)
                    .FirstOrDefault(x => x["period"].AsInt32 == 2)?["time"]["added"].AsInt32 ?? 0;
                int Axis(BsonDocument entry) => entry["period"].AsInt32 == 1 ?
                    entry["time"]["minute"].AsInt32 + entry["time"]["added"].AsInt32 :
                    45 + firstAdded + entry["time"]["minute"].AsInt32 - 45 + entry["time"]["added"].AsInt32;
                int start = lineup["starting"].AsBoolean ? 0 : Axis(entering!);
                int end = 90 + firstAdded + secondAdded;
                var left = subs.FirstOrDefault(x => x["id_player_out"].AsObjectId == pid);
                if (left is not null) end = Math.Min(end, Axis(left));
                var sentOff = events.Where(x => x["id_player"].AsObjectId == pid && x["type"].AsString == "czerwona")
                    .OrderBy(x => x.GetValue("sequence", 0).AsInt32).FirstOrDefault();
                if (sentOff is not null) end = Math.Min(end, Axis(sentOff));
                appearances++; minutes += Math.Max(0, end - start);
            }
            return Results.Ok(new { playerId, leagueId = leagueId?.ToString(), teamId = teamId?.ToString(), appearances, minutes,
                goals, assists, yellowCards = yellow, redCards = red });
        });
    }
    private static IResult Bad() => Results.Json(new { code = "validation_error", message = "Nieprawidłowy identyfikator.", errors = new { } }, statusCode: 400);
    private static IResult Missing() => Results.Json(new { code = "not_found", message = "Nie znaleziono zawodnika.", errors = new { } }, statusCode: 404);
}
