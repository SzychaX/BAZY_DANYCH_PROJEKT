using System.Globalization;
using System.Text.Json;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Football.Mongo.Api;

internal static class MatchEndpoints
{
    private static readonly Dictionary<string, string> Status = new()
    {
        ["scheduled"] = "zaplanowany", ["in_progress"] = "w trakcie", ["finished"] = "zakończony", ["cancelled"] = "odwołany"
    };
    private static readonly string[] Fields = ["leagueId", "roundId", "stadiumId", "hostTeamId", "guestTeamId", "refereeIds", "gameDate", "status"];
    private static readonly string[] Stored = ["id_league", "id_round", "id_stadium", "id_host", "id_guest"];

    public static void Map(WebApplication app, IMongoDatabase db)
    {
        var col = db.GetCollection<BsonDocument>("matches");

        app.MapGet("/api/v1/matches", async (HttpRequest req) =>
        {
            var allowed = new[] { "page", "pageSize", "sort", "direction", "leagueId", "roundId", "teamId", "status" };
            if (req.Query.Keys.Any(k => !allowed.Contains(k))) return Bad("Nieznany parametr.");
            int page = 1, size = 20;
            if ((req.Query.ContainsKey("page") && (!int.TryParse(req.Query["page"], out page) || page < 1 || page > 100000)) ||
                (req.Query.ContainsKey("pageSize") && (!int.TryParse(req.Query["pageSize"], out size) || size is < 1 or > 100)) ||
                (req.Query.ContainsKey("sort") && req.Query["sort"] != "gameDate") ||
                (req.Query.ContainsKey("direction") && req.Query["direction"] != "asc" && req.Query["direction"] != "desc"))
                return Bad("Nieprawidłowe parametry listy.");
            var b = Builders<BsonDocument>.Filter;
            var filters = new List<FilterDefinition<BsonDocument>>();
            foreach (var (param, field) in new[] { ("leagueId", "id_league"), ("roundId", "id_round"), ("teamId", "") })
            {
                if (!req.Query.TryGetValue(param, out var value) || string.IsNullOrEmpty(value)) continue;
                if (!ObjectId.TryParse(value, out var id)) return Bad("Nieprawidłowy identyfikator filtra.");
                filters.Add(param == "teamId" ? b.Or(b.Eq("id_host", id), b.Eq("id_guest", id)) : b.Eq(field, id));
            }
            if (req.Query.TryGetValue("status", out var status) && !string.IsNullOrEmpty(status))
            {
                if (!Status.TryGetValue(status!, out var stored)) return Bad("Nieprawidłowy status.");
                filters.Add(b.Eq("status", stored));
            }
            var filter = filters.Count == 0 ? b.Empty : b.And(filters);
            var order = req.Query["direction"] == "desc" ? Builders<BsonDocument>.Sort.Descending("game_date").Ascending("_id")
                : Builders<BsonDocument>.Sort.Ascending("game_date").Ascending("_id");
            var total = await col.CountDocumentsAsync(filter);
            var docs = await col.Find(filter).Sort(order).Skip((page - 1) * size).Limit(size).ToListAsync();
            return Results.Ok(new { items = docs.Select(Present), page, pageSize = size, total });
        });
        app.MapGet("/api/v1/matches/{id}", async (string id) =>
        {
            if (!ObjectId.TryParse(id, out var oid)) return Bad("Nieprawidłowy identyfikator.");
            var doc = await col.Find(new BsonDocument("_id", oid)).FirstOrDefaultAsync();
            return doc is null ? Missing() : Results.Ok(Present(doc));
        });
        app.MapPost("/api/v1/matches", async (JsonElement body) =>
        {
            var parsed = await Parse(db, body);
            if (parsed.Error is not null) return Bad(parsed.Error);
            var doc = parsed.Doc!;
            doc["_id"] = ObjectId.GenerateNewId();
            doc["result"] = new BsonDocument { { "host_score", 0 }, { "guest_score", 0 } };
            foreach (var field in new[] { "period_ends", "lineup", "substitutions", "incident" }) doc[field] = new BsonArray();
            await col.InsertOneAsync(doc);
            return Results.Created($"/api/v1/matches/{doc["_id"]}", Present(doc));
        });
        app.MapPut("/api/v1/matches/{id}", async (string id, JsonElement body) =>
        {
            if (!ObjectId.TryParse(id, out var oid)) return Bad("Nieprawidłowy identyfikator.");
            var existing = await col.Find(new BsonDocument("_id", oid)).FirstOrDefaultAsync();
            if (existing is null) return Missing();
            var parsed = await Parse(db, body);
            if (parsed.Error is not null) return Bad(parsed.Error);
            var doc = parsed.Doc!;
            bool changedTeams = doc["id_host"] != existing["id_host"] || doc["id_guest"] != existing["id_guest"] ||
                doc["id_league"] != existing["id_league"] || doc["id_round"] != existing["id_round"] || doc["game_date"] != existing["game_date"];
            if (changedTeams && new[] { "lineup", "substitutions", "incident" }.Any(k => existing[k].AsBsonArray.Count > 0))
                return Results.Json(new { code = "match_has_details", message = "Mecz ma skład lub zdarzenia.", errors = new { } }, statusCode: 409);
            var updates = doc.Select(x => Builders<BsonDocument>.Update.Set(x.Name, x.Value));
            var changed = await col.FindOneAndUpdateAsync(new BsonDocument("_id", oid), Builders<BsonDocument>.Update.Combine(updates),
                new FindOneAndUpdateOptions<BsonDocument> { ReturnDocument = ReturnDocument.After });
            return changed is null ? Missing() : Results.Ok(Present(changed));
        });
        app.MapDelete("/api/v1/matches/{id}", async (string id) =>
        {
            if (!ObjectId.TryParse(id, out var oid)) return Bad("Nieprawidłowy identyfikator.");
            var doc = await col.Find(new BsonDocument("_id", oid)).FirstOrDefaultAsync();
            if (doc is null) return Missing();
            if (new[] { "lineup", "substitutions", "incident", "period_ends" }.Any(k => doc[k].AsBsonArray.Count > 0))
                return Results.Json(new { code = "in_use", message = "Mecz zawiera powiązane dane.", errors = new { } }, statusCode: 409);
            return (await col.DeleteOneAsync(new BsonDocument("_id", oid))).DeletedCount == 0 ? Missing() : Results.NoContent();
        });
    }

    private static async Task<(BsonDocument? Doc, string? Error)> Parse(IMongoDatabase db, JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object || body.EnumerateObject().Any(p => !Fields.Contains(p.Name)) ||
            Fields.Any(f => !body.TryGetProperty(f, out _))) return (null, "Nieprawidłowe pola meczu.");
        var doc = new BsonDocument();
        for (int i = 0; i < Stored.Length; i++)
        {
            var v = body.GetProperty(Fields[i]);
            if (v.ValueKind != JsonValueKind.String || !ObjectId.TryParse(v.GetString(), out var id)) return (null, $"Nieprawidłowe pole {Fields[i]}.");
            doc[Stored[i]] = id;
        }
        if (doc["id_host"] == doc["id_guest"]) return (null, "Drużyny muszą być różne.");
        var refArray = body.GetProperty("refereeIds");
        if (refArray.ValueKind != JsonValueKind.Array) return (null, "Nieprawidłowa lista sędziów.");
        var refs = new BsonArray();
        foreach (var v in refArray.EnumerateArray())
        {
            if (v.ValueKind != JsonValueKind.String || !ObjectId.TryParse(v.GetString(), out var id) || refs.Contains(id)) return (null, "Nieprawidłowa lista sędziów.");
            refs.Add(id);
        }
        var gameDate = body.GetProperty("gameDate");
        if (gameDate.ValueKind != JsonValueKind.String || !DateTimeOffset.TryParse(gameDate.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
            !(gameDate.GetString()!.EndsWith('Z') || RegexOffset().IsMatch(gameDate.GetString()!))) return (null, "Data meczu musi zawierać strefę czasową.");
        var status = body.GetProperty("status");
        if (status.ValueKind != JsonValueKind.String || !Status.TryGetValue(status.GetString()!, out var storedStatus)) return (null, "Nieprawidłowy status.");
        var league = await db.GetCollection<BsonDocument>("leagues").Find(new BsonDocument("_id", doc["id_league"])).FirstOrDefaultAsync();
        if (league is null || !league["round"].AsBsonArray.Any(r => r["id"] == doc["id_round"]) ||
            !league["teams"].AsBsonArray.Contains(doc["id_host"]) || !league["teams"].AsBsonArray.Contains(doc["id_guest"]))
            return (null, "Liga, kolejka lub drużyny są nieprawidłowe.");
        if (!await db.GetCollection<BsonDocument>("stadiums").Find(new BsonDocument("_id", doc["id_stadium"])).AnyAsync()) return (null, "Stadion nie istnieje.");
        var count = await db.GetCollection<BsonDocument>("referees").CountDocumentsAsync(Builders<BsonDocument>.Filter.In("_id", refs));
        if (count != refs.Count) return (null, "Nie znaleziono sędziego.");
        doc["referees"] = refs; doc["game_date"] = new BsonDateTime(date.UtcDateTime); doc["status"] = storedStatus;
        return (doc, null);
    }

    private static System.Text.RegularExpressions.Regex RegexOffset() => new(@"[+-]\d{2}:\d{2}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static object Present(BsonDocument d)
    {
        int host = 0, guest = 0;
        foreach (var v in d["incident"].AsBsonArray)
        {
            var e = v.AsBsonDocument;
            if (e["type"].AsString is not ("gol" or "karny" or "samobój")) continue;
            bool isHost = e["id_team"] == d["id_host"];
            if (e["type"] == "samobój") isHost = !isHost;
            if (isHost) host++; else guest++;
        }
        return new { id = d["_id"].AsObjectId.ToString(), leagueId = d["id_league"].AsObjectId.ToString(),
            roundId = d["id_round"].AsObjectId.ToString(), stadiumId = d["id_stadium"].AsObjectId.ToString(),
            hostTeamId = d["id_host"].AsObjectId.ToString(), guestTeamId = d["id_guest"].AsObjectId.ToString(),
            refereeIds = d["referees"].AsBsonArray.Select(x => x.AsObjectId.ToString()), gameDate = d["game_date"].ToUniversalTime(),
            status = Status.First(s => s.Value == d["status"].AsString).Key, result = new { hostScore = host, guestScore = guest } };
    }

    private static IResult Bad(string message) => Results.Json(new { code = "validation_error", message, errors = new { } }, statusCode: 400);
    private static IResult Missing() => Results.Json(new { code = "not_found", message = "Nie znaleziono meczu.", errors = new { } }, statusCode: 404);
}
