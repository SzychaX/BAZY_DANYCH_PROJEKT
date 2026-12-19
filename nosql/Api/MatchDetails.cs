using System.Text.Json;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Football.Mongo.Api;

internal static class MatchDetails
{
    private static readonly Dictionary<string, string> Types = new()
    { ["goal"] = "gol", ["penalty_goal"] = "karny", ["own_goal"] = "samobój", ["yellow_card"] = "żółta", ["red_card"] = "czerwona" };

    public static void Map(WebApplication app, IMongoDatabase db)
    {
        var col = db.GetCollection<BsonDocument>("matches");
        app.MapGet("/api/v1/matches/{matchId}/lineup", async (string matchId) =>
        {
            if (!ObjectId.TryParse(matchId, out var id)) return Bad();
            var match = await Get(col, id);
            return match is null ? Missing() : Results.Ok(new { items = match["lineup"].AsBsonArray.Select(LineupDto) });
        });
        app.MapPut("/api/v1/matches/{matchId}/lineup", async (string matchId, JsonElement body) =>
        {
            if (!ObjectId.TryParse(matchId, out var id)) return Bad();
            var match = await Get(col, id);
            if (match is null) return Missing();
            if (!Items(body, out var items)) return Bad();
            if (match["incident"].AsBsonArray.Count > 0 || match["substitutions"].AsBsonArray.Count > 0)
                return Conflict("Nie można zmienić składu meczu ze zdarzeniami lub zmianami.");
            var lineup = new BsonArray();
            var used = new HashSet<ObjectId>();
            foreach (var item in items.EnumerateArray())
            {
                if (!ObjectShape(item, ["teamId", "playerId", "starting"]) || !ReadId(item, "teamId", out var team) ||
                    !ReadId(item, "playerId", out var player) || item.GetProperty("starting").ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                    !used.Add(player) || !IsMatchTeam(match, team) || !await HasContract(db, match, player, team))
                    return Bad("Nieprawidłowy skład lub zawodnik nie ma kontraktu z drużyną w dniu meczu.");
                lineup.Add(new BsonDocument { { "id", ObjectId.GenerateNewId() }, { "id_team", team }, { "id_player", player }, { "starting", item.GetProperty("starting").GetBoolean() } });
            }
            var changed = await Change(col, match, Builders<BsonDocument>.Update.Set("lineup", lineup));
            return !changed ? Conflict("Mecz zmienił się podczas zapisu.") : Results.Ok(new { items = lineup.Select(LineupDto) });
        });
        app.MapGet("/api/v1/matches/{matchId}/period-ends", async (string matchId) =>
        {
            if (!ObjectId.TryParse(matchId, out var id)) return Bad();
            var match = await Get(col, id);
            return match is null ? Missing() : Results.Ok(new { items = match["period_ends"].AsBsonArray.Select(PeriodDto) });
        });
        app.MapPut("/api/v1/matches/{matchId}/period-ends", async (string matchId, JsonElement body) =>
        {
            if (!ObjectId.TryParse(matchId, out var id)) return Bad();
            var match = await Get(col, id);
            if (match is null) return Missing();
            if (!Items(body, out var items)) return Bad();
            var ends = new BsonArray();
            var periods = new HashSet<int>();
            foreach (var item in items.EnumerateArray())
            {
                if (!ObjectShape(item, ["period", "time"]) || !ReadTime(item, out var period, out var time) ||
                    !periods.Add(period) || time["minute"].AsInt32 != (period == 1 ? 45 : 90)) return Bad("Nieprawidłowy czas końca połowy.");
                ends.Add(new BsonDocument { { "period", period }, { "time", time } });
            }
            foreach (var entry in match["incident"].AsBsonArray.Concat(match["substitutions"].AsBsonArray).Select(x => x.AsBsonDocument))
                if (ends.Any(e => e["period"] == entry["period"] && TimeNumber(entry["time"].AsBsonDocument) > TimeNumber(e["time"].AsBsonDocument)))
                    return Conflict("Zdarzenie wypada po końcu połowy.");
            var changed = await Change(col, match, Builders<BsonDocument>.Update.Set("period_ends", ends));
            return !changed ? Conflict("Mecz zmienił się podczas zapisu.") : Results.Ok(new { items = ends.Select(PeriodDto) });
        });

        app.MapGet("/api/v1/matches/{matchId}/{kind}", async (string matchId, string kind) =>
        {
            if (kind is not ("events" or "substitutions")) return Missing();
            if (!ObjectId.TryParse(matchId, out var id)) return Bad();
            var match = await Get(col, id);
            return match is null ? Missing() : Results.Ok(new { items = Entries(match, kind).Select(x => DetailDto(kind, id, x.AsBsonDocument)) });
        });
        app.MapGet("/api/v1/matches/{matchId}/{kind}/{entryId}", async (string matchId, string kind, string entryId) =>
        {
            if (kind is not ("events" or "substitutions")) return Missing();
            if (!ObjectId.TryParse(matchId, out var id) || !ObjectId.TryParse(entryId, out var eid)) return Bad();
            var match = await Get(col, id);
            var entry = match is null ? null : Entries(match, kind).Select(x => x.AsBsonDocument).FirstOrDefault(x => x["id"].AsObjectId == eid);
            return entry is null ? Missing() : Results.Ok(DetailDto(kind, id, entry));
        });
        app.MapPost("/api/v1/matches/{matchId}/{kind}", async (string matchId, string kind, JsonElement body) =>
        {
            if (kind is not ("events" or "substitutions")) return Missing();
            if (!ObjectId.TryParse(matchId, out var id)) return Bad();
            var match = await Get(col, id);
            if (match is null) return Missing();
            var entry = Parse(kind, body);
            if (entry is null) return Bad("Nieprawidłowe dane zdarzenia.");
            var validation = await ValidateEntry(db, match, kind, entry, null);
            if (validation is not null) return Conflict(validation);
            var eid = ObjectId.GenerateNewId(); entry.InsertAt(0, new BsonElement("id", eid));
            var newEntries = new BsonArray(Entries(match, kind)) { entry };
            var updated = await SaveEntries(col, match, kind, newEntries);
            return !updated ? Conflict("Mecz zmienił się podczas zapisu.") : Results.Created($"/api/v1/matches/{id}/{kind}/{eid}", DetailDto(kind, id, entry));
        });
        app.MapPut("/api/v1/matches/{matchId}/{kind}/{entryId}", async (string matchId, string kind, string entryId, JsonElement body) =>
        {
            if (kind is not ("events" or "substitutions")) return Missing();
            if (!ObjectId.TryParse(matchId, out var id) || !ObjectId.TryParse(entryId, out var eid)) return Bad();
            var match = await Get(col, id);
            if (match is null || !Entries(match, kind).Any(x => x["id"].AsObjectId == eid)) return Missing();
            var entry = Parse(kind, body);
            if (entry is null) return Bad("Nieprawidłowe dane zdarzenia.");
            var validation = await ValidateEntry(db, match, kind, entry, eid);
            if (validation is not null) return Conflict(validation);
            entry.InsertAt(0, new BsonElement("id", eid));
            var replacement = new BsonArray(Entries(match, kind).Select(x => x["id"].AsObjectId == eid ? entry : x));
            return !await SaveEntries(col, match, kind, replacement) ? Conflict("Mecz zmienił się podczas zapisu.") : Results.Ok(DetailDto(kind, id, entry));
        });
        app.MapDelete("/api/v1/matches/{matchId}/{kind}/{entryId}", async (string matchId, string kind, string entryId) =>
        {
            if (kind is not ("events" or "substitutions")) return Missing();
            if (!ObjectId.TryParse(matchId, out var id) || !ObjectId.TryParse(entryId, out var eid)) return Bad();
            var match = await Get(col, id);
            if (match is null || !Entries(match, kind).Any(x => x["id"].AsObjectId == eid)) return Missing();
            var replacement = new BsonArray(Entries(match, kind).Where(x => x["id"].AsObjectId != eid));
            return !await SaveEntries(col, match, kind, replacement) ? Conflict("Mecz zmienił się podczas zapisu.") : Results.NoContent();
        });
    }

    private static BsonDocument? Parse(string kind, JsonElement body)
    {
        string[] fields = kind == "events" ? ["type", "teamId", "playerId", "assistPlayerId", "period", "time", "sequence", "description"]
            : ["teamId", "playerOutId", "playerInId", "period", "time", "sequence"];
        if (!ObjectShape(body, fields) || !ReadId(body, "teamId", out var team) || !ReadTime(body, out var period, out var time) ||
            body.GetProperty("sequence").ValueKind != JsonValueKind.Number || !body.GetProperty("sequence").TryGetInt32(out var seq) || seq < 1) return null;
        var doc = new BsonDocument { { "id_team", team }, { "period", period }, { "time", time }, { "sequence", seq } };
        if (kind == "events")
        {
            var type = body.GetProperty("type"); var assist = body.GetProperty("assistPlayerId"); var desc = body.GetProperty("description");
            if (type.ValueKind != JsonValueKind.String || !Types.TryGetValue(type.GetString()!, out var storedType) ||
                !ReadId(body, "playerId", out var player) || desc.ValueKind != JsonValueKind.String || desc.GetString()!.Length > 1000) return null;
            BsonValue assistValue = BsonNull.Value;
            if (assist.ValueKind != JsonValueKind.Null)
            {
                if (assist.ValueKind != JsonValueKind.String || !ObjectId.TryParse(assist.GetString(), out var aid) || aid == player) return null;
                if (storedType is not ("gol" or "karny")) return null;
                assistValue = new BsonObjectId(aid);
            }
            doc["type"] = storedType; doc["id_player"] = player; doc["id_assist"] = assistValue; doc["description"] = desc.GetString()!.Trim();
        }
        else
        {
            if (!ReadId(body, "playerOutId", out var playerOut) || !ReadId(body, "playerInId", out var playerIn) || playerOut == playerIn) return null;
            doc["id_player_out"] = playerOut; doc["id_player_in"] = playerIn;
        }
        return doc;
    }

    private static async Task<string?> ValidateEntry(IMongoDatabase db, BsonDocument match, string kind, BsonDocument entry, ObjectId? except)
    {
        var team = entry["id_team"].AsObjectId;
        if (!IsMatchTeam(match, team)) return "Drużyna nie uczestniczy w meczu.";
        var players = kind == "events" ? new[] { entry["id_player"], entry["id_assist"] } : new[] { entry["id_player_out"], entry["id_player_in"] };
        foreach (var player in players.Where(p => !p.IsBsonNull))
        {
            var pid = player.AsObjectId;
            if (!match["lineup"].AsBsonArray.Any(x => x["id_team"].AsObjectId == team && x["id_player"].AsObjectId == pid) ||
                !await HasContract(db, match, pid, team)) return "Zawodnik musi być w składzie i posiadać kontrakt z drużyną w dniu meczu.";
        }
        if (kind == "substitutions")
        {
            var lineup = match["lineup"].AsBsonArray.Select(x => x.AsBsonDocument).ToArray();
            var entering = lineup.First(x => x["id_player"] == entry["id_player_in"]);
            if (entering["starting"].AsBoolean) return "Zawodnik wchodzący musi być rezerwowym.";
            var others = match["substitutions"].AsBsonArray.Select(x => x.AsBsonDocument)
                .Where(x => except is null || x["id"].AsObjectId != except).ToArray();
            if (others.Any(x => x["id_player_out"] == entry["id_player_out"] || x["id_player_in"] == entry["id_player_in"]))
                return "Zawodnik został już uwzględniony w innej zmianie.";
        }
        var sameSequence = match["incident"].AsBsonArray.Concat(match["substitutions"].AsBsonArray).Select(x => x.AsBsonDocument)
            .Any(x => x.GetValue("sequence", 0).AsInt32 == entry["sequence"].AsInt32 && (except is null || x["id"].AsObjectId != except));
        if (sameSequence) return "Numer kolejności jest już używany.";
        if (match["period_ends"].AsBsonArray.Any(e => e["period"] == entry["period"] && TimeNumber(entry["time"].AsBsonDocument) > TimeNumber(e["time"].AsBsonDocument)))
            return "Zdarzenie wypada po końcu połowy.";
        return null;
    }
    private static async Task<bool> HasContract(IMongoDatabase db, BsonDocument match, ObjectId player, ObjectId team)
    {
        var doc = await db.GetCollection<BsonDocument>("players").Find(new BsonDocument("_id", player)).FirstOrDefaultAsync();
        var date = match["game_date"].ToUniversalTime().Date;
        return doc is not null && doc["contracts"].AsBsonArray.Any(c => c["id_team"].AsObjectId == team &&
            c["date_from"].ToUniversalTime() <= date && (c["date_to"].IsBsonNull || c["date_to"].ToUniversalTime() >= date));
    }
    private static async Task<bool> SaveEntries(IMongoCollection<BsonDocument> col, BsonDocument match, string kind, BsonArray entries)
    {
        var field = kind == "events" ? "incident" : "substitutions";
        var update = Builders<BsonDocument>.Update.Set(field, entries);
        if (kind == "events")
        {
            int home = 0, away = 0;
            foreach (var v in entries)
            {
                var e = v.AsBsonDocument; var type = e["type"].AsString;
                if (type is not ("gol" or "karny" or "samobój")) continue;
                bool host = e["id_team"] == match["id_host"];
                if (type == "samobój") host = !host;
                if (host) home++; else away++;
            }
            update = update.Set("result", new BsonDocument { { "host_score", home }, { "guest_score", away } });
        }
        return await Change(col, match, update);
    }
    private static async Task<bool> Change(IMongoCollection<BsonDocument> col, BsonDocument match, UpdateDefinition<BsonDocument> update)
    {
        var filter = new BsonDocument { { "_id", match["_id"] }, { "lineup", match["lineup"] }, { "incident", match["incident"] },
            { "substitutions", match["substitutions"] }, { "period_ends", match["period_ends"] }, { "id_host", match["id_host"] }, { "id_guest", match["id_guest"] },
            { "id_league", match["id_league"] }, { "id_round", match["id_round"] }, { "game_date", match["game_date"] } };
        return (await col.UpdateOneAsync(filter, update)).MatchedCount == 1;
    }
    private static BsonArray Entries(BsonDocument match, string kind) => match[kind == "events" ? "incident" : "substitutions"].AsBsonArray;
    private static bool IsMatchTeam(BsonDocument m, ObjectId team) => m["id_host"].AsObjectId == team || m["id_guest"].AsObjectId == team;
    private static Task<BsonDocument> Get(IMongoCollection<BsonDocument> col, ObjectId id) => col.Find(new BsonDocument("_id", id)).FirstOrDefaultAsync();
    private static bool ReadId(JsonElement e, string field, out ObjectId id)
    { id = default; return e.TryGetProperty(field, out var v) && v.ValueKind == JsonValueKind.String && ObjectId.TryParse(v.GetString(), out id); }
    private static bool Items(JsonElement body, out JsonElement items)
    { items = default; return ObjectShape(body, ["items"]) && body.TryGetProperty("items", out items) && items.ValueKind == JsonValueKind.Array; }
    private static bool ObjectShape(JsonElement e, string[] fields) =>
        e.ValueKind == JsonValueKind.Object && e.EnumerateObject().Count() == fields.Length && fields.All(f => e.TryGetProperty(f, out _));
    private static bool ReadTime(JsonElement e, out int period, out BsonDocument time)
    {
        period = 0; time = new BsonDocument();
        if (!e.TryGetProperty("period", out var p) || p.ValueKind != JsonValueKind.Number || !p.TryGetInt32(out period) || period is not (1 or 2) ||
            !e.TryGetProperty("time", out var t) || !ObjectShape(t, ["minute", "added"]) ||
            t.GetProperty("minute").ValueKind != JsonValueKind.Number || !t.GetProperty("minute").TryGetInt32(out var minute) ||
            t.GetProperty("added").ValueKind != JsonValueKind.Number || !t.GetProperty("added").TryGetInt32(out var added) ||
            minute < (period == 1 ? 0 : 46) || minute > (period == 1 ? 45 : 90) || added < 0 ||
            (added > 0 && minute != (period == 1 ? 45 : 90))) return false;
        time = new BsonDocument { { "minute", minute }, { "added", added } }; return true;
    }
    private static int TimeNumber(BsonDocument time) => time["minute"].AsInt32 + time["added"].AsInt32;
    private static object LineupDto(BsonValue value) => new { teamId = value["id_team"].AsObjectId.ToString(), playerId = value["id_player"].AsObjectId.ToString(), starting = value["starting"].AsBoolean };
    private static object PeriodDto(BsonValue value) => new { period = value["period"].AsInt32, time = TimeDto(value["time"].AsBsonDocument) };
    private static object TimeDto(BsonDocument time) => new { minute = time["minute"].AsInt32, added = time["added"].AsInt32 };
    private static object DetailDto(string kind, ObjectId matchId, BsonDocument e)
    {
        if (kind == "events") return new { id = e["id"].AsObjectId.ToString(), matchId = matchId.ToString(), type = Types.First(x => x.Value == e["type"].AsString).Key,
            teamId = e["id_team"].AsObjectId.ToString(), playerId = e["id_player"].AsObjectId.ToString(),
            assistPlayerId = e["id_assist"].IsBsonNull ? null : e["id_assist"].AsObjectId.ToString(),
            period = e["period"].AsInt32, time = TimeDto(e["time"].AsBsonDocument), sequence = e.GetValue("sequence", 0).AsInt32, description = e["description"].AsString };
        return new { id = e["id"].AsObjectId.ToString(), matchId = matchId.ToString(), teamId = e["id_team"].AsObjectId.ToString(),
            playerOutId = e["id_player_out"].AsObjectId.ToString(), playerInId = e["id_player_in"].AsObjectId.ToString(),
            period = e["period"].AsInt32, time = TimeDto(e["time"].AsBsonDocument), sequence = e.GetValue("sequence", 0).AsInt32 };
    }
    private static IResult Bad(string message = "Nieprawidłowe dane.") => Results.Json(new { code = "validation_error", message, errors = new { } }, statusCode: 400);
    private static IResult Missing() => Results.Json(new { code = "not_found", message = "Nie znaleziono rekordu.", errors = new { } }, statusCode: 404);
    private static IResult Conflict(string message) => Results.Json(new { code = "conflict", message, errors = new { } }, statusCode: 409);
}
