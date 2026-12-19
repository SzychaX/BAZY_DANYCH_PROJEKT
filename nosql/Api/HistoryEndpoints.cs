using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Football.Mongo.Api;

internal static class HistoryEndpoints
{
    private sealed record Spec(string ParentCollection, string Array, string[] Fields, Dictionary<string, string> Refs);
    private static readonly Dictionary<string, Spec> Specs = new()
    {
        ["contracts"] = new("players", "contracts", ["teamId", "position", "startDate", "endDate", "shirtNumber", "salary", "currency"], new() { ["teamId"] = "teams" }),
        ["transfers"] = new("players", "transfers", ["fromTeamId", "toTeamId", "transferDate", "amount", "currency"], new() { ["fromTeamId"] = "teams", ["toTeamId"] = "teams" }),
        ["injuries"] = new("players", "injuries", ["type", "startDate", "endDate", "description"], new()),
        ["employments"] = new("coaches", "teams", ["teamId", "startDate", "endDate", "role"], new() { ["teamId"] = "teams" })
    };
    private static readonly string[] Positions = ["goalkeeper", "defender", "midfielder", "forward", "other"];
    private static readonly string[] Injuries = ["fracture", "strain", "sprain", "other"];
    private static readonly string[] Roles = ["head_coach", "assistant_coach", "other"];

    public static void Map(WebApplication app, IMongoDatabase db)
    {
        app.MapGet("/api/v1/{resource}/{parentId}/{kind}", async (string resource, string parentId, string kind) =>
        {
            if (!TrySpec(resource, kind, out var spec)) return Missing();
            if (!ObjectId.TryParse(parentId, out var pid)) return Bad("Nieprawidłowy identyfikator.");
            var parent = await Parent(db, spec, pid);
            return parent is null ? Missing() : Results.Ok(new { items = parent[spec.Array].AsBsonArray.Select(x => Present(kind, pid, x.AsBsonDocument)) });
        });
        app.MapGet("/api/v1/{resource}/{parentId}/{kind}/{id}", async (string resource, string parentId, string kind, string id) =>
        {
            if (!TrySpec(resource, kind, out var spec)) return Missing();
            if (!ObjectId.TryParse(parentId, out var pid) || !ObjectId.TryParse(id, out var oid)) return Bad("Nieprawidłowy identyfikator.");
            var parent = await Parent(db, spec, pid);
            var item = parent?[spec.Array].AsBsonArray.Select(x => x.AsBsonDocument).FirstOrDefault(d => d["id"].AsObjectId == oid);
            return item is null ? Missing() : Results.Ok(Present(kind, pid, item));
        });
        app.MapPost("/api/v1/{resource}/{parentId}/{kind}", async (string resource, string parentId, string kind, JsonElement body) =>
        {
            if (!TrySpec(resource, kind, out var spec)) return Missing();
            if (!ObjectId.TryParse(parentId, out var pid)) return Bad("Nieprawidłowy identyfikator.");
            var parsed = await Parse(db, kind, spec, body);
            if (parsed.Error is not null) return Bad(parsed.Error);
            var parent = await Parent(db, spec, pid);
            if (parent is null) return Missing();
            if (kind == "contracts" && Overlap(parent[spec.Array].AsBsonArray, parsed.Doc!, null)) return Conflict("Okres kontraktu nakłada się na istniejący.");
            var item = parsed.Doc!;
            var oid = ObjectId.GenerateNewId();
            item.InsertAt(0, new BsonElement("id", oid));
            var original = parent[spec.Array].AsBsonArray;
            var filter = new BsonDocument { { "_id", pid }, { spec.Array, original } };
            var updated = await db.GetCollection<BsonDocument>(spec.ParentCollection).UpdateOneAsync(filter, Builders<BsonDocument>.Update.Push(spec.Array, item));
            if (updated.ModifiedCount == 0) return Conflict("Dane zmieniły się podczas zapisu. Spróbuj ponownie.");
            return Results.Created($"/api/v1/{resource}/{pid}/{kind}/{oid}", Present(kind, pid, item));
        });
        app.MapPut("/api/v1/{resource}/{parentId}/{kind}/{id}", async (string resource, string parentId, string kind, string id, JsonElement body) =>
        {
            if (!TrySpec(resource, kind, out var spec)) return Missing();
            if (!ObjectId.TryParse(parentId, out var pid) || !ObjectId.TryParse(id, out var oid)) return Bad("Nieprawidłowy identyfikator.");
            var parsed = await Parse(db, kind, spec, body);
            if (parsed.Error is not null) return Bad(parsed.Error);
            var parent = await Parent(db, spec, pid);
            if (parent is null) return Missing();
            var original = parent[spec.Array].AsBsonArray;
            if (!original.Any(x => x["id"].AsObjectId == oid)) return Missing();
            if (kind == "contracts" && await HasDependentMatch(db, pid, original.First(x => x["id"].AsObjectId == oid).AsBsonDocument))
                return Conflict("Kontrakt jest powiązany ze składem meczu i nie może zostać zmieniony.");
            if (kind == "contracts" && Overlap(original, parsed.Doc!, oid)) return Conflict("Okres kontraktu nakłada się na istniejący.");
            var item = parsed.Doc!;
            item.InsertAt(0, new BsonElement("id", oid));
            var replacement = new BsonArray(original.Select(x => x["id"].AsObjectId == oid ? item : x));
            var filter = new BsonDocument { { "_id", pid }, { spec.Array, original } };
            var changed = await db.GetCollection<BsonDocument>(spec.ParentCollection).UpdateOneAsync(filter, Builders<BsonDocument>.Update.Set(spec.Array, replacement));
            return changed.MatchedCount == 0 ? Conflict("Dane zmieniły się podczas zapisu. Spróbuj ponownie.") : Results.Ok(Present(kind, pid, item));
        });
        app.MapDelete("/api/v1/{resource}/{parentId}/{kind}/{id}", async (string resource, string parentId, string kind, string id) =>
        {
            if (!TrySpec(resource, kind, out var spec)) return Missing();
            if (!ObjectId.TryParse(parentId, out var pid) || !ObjectId.TryParse(id, out var oid)) return Bad("Nieprawidłowy identyfikator.");
            var parent = await Parent(db, spec, pid);
            if (parent is null) return Missing();
            var original = parent[spec.Array].AsBsonArray;
            if (!original.Any(x => x["id"].AsObjectId == oid)) return Missing();
            if (kind == "contracts" && await HasDependentMatch(db, pid, original.First(x => x["id"].AsObjectId == oid).AsBsonDocument))
                return Conflict("Kontrakt jest powiązany ze składem meczu i nie może zostać usunięty.");
            var replacement = new BsonArray(original.Where(x => x["id"].AsObjectId != oid));
            var filter = new BsonDocument { { "_id", pid }, { spec.Array, original } };
            var changed = await db.GetCollection<BsonDocument>(spec.ParentCollection).UpdateOneAsync(filter, Builders<BsonDocument>.Update.Set(spec.Array, replacement));
            return changed.ModifiedCount == 0 ? Conflict("Dane zmieniły się podczas zapisu. Spróbuj ponownie.") : Results.NoContent();
        });
    }

    private static bool TrySpec(string resource, string kind, out Spec spec)
    {
        if (Specs.TryGetValue(kind, out spec!) && (resource == "players" && spec.ParentCollection == "players" || resource == "coaches" && spec.ParentCollection == "coaches")) return true;
        spec = null!; return false;
    }
    private static Task<BsonDocument> Parent(IMongoDatabase db, Spec spec, ObjectId id) =>
        db.GetCollection<BsonDocument>(spec.ParentCollection).Find(new BsonDocument("_id", id)).FirstOrDefaultAsync();

    private static async Task<(BsonDocument? Doc, string? Error)> Parse(IMongoDatabase db, string kind, Spec spec, JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object || body.EnumerateObject().Any(x => !spec.Fields.Contains(x.Name)) ||
            spec.Fields.Any(f => !body.TryGetProperty(f, out _))) return (null, "Nieprawidłowe pola.");
        var doc = new BsonDocument();
        foreach (var (field, target) in spec.Refs)
        {
            var v = body.GetProperty(field);
            if (v.ValueKind != JsonValueKind.String || !ObjectId.TryParse(v.GetString(), out var id)) return (null, $"Nieprawidłowe pole {field}.");
            if (!await db.GetCollection<BsonDocument>(target).Find(new BsonDocument("_id", id)).AnyAsync()) return (null, $"Nie znaleziono drużyny dla pola {field}.");
            doc[field switch { "teamId" => "id_team", "fromTeamId" => "id_team_from", _ => "id_team_to" }] = id;
        }
        if (kind == "transfers" && doc["id_team_from"] == doc["id_team_to"]) return (null, "Drużyny transferu muszą być różne.");
        foreach (var field in kind == "transfers" ? new[] { "transferDate" } : new[] { "startDate", "endDate" })
        {
            var v = body.GetProperty(field);
            string stored = field switch { "startDate" => "date_from", "endDate" => "date_to", _ => "transfer_date" };
            if (field == "endDate" && v.ValueKind == JsonValueKind.Null) { doc[stored] = BsonNull.Value; continue; }
            if (v.ValueKind != JsonValueKind.String || !DateOnly.TryParseExact(v.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return (null, $"Nieprawidłowa data {field}.");
            doc[stored] = new BsonDateTime(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        }
        if (kind != "transfers" && !doc["date_to"].IsBsonNull && doc["date_to"].ToUniversalTime() < doc["date_from"].ToUniversalTime())
            return (null, "Data końcowa nie może być wcześniejsza od początkowej.");
        if (kind == "contracts")
        {
            int position = Index(body.GetProperty("position"), Positions);
            if (position < 0) return (null, "Nieprawidłowa pozycja.");
            doc["id_position"] = position;
            var shirt = body.GetProperty("shirtNumber");
            if (shirt.ValueKind == JsonValueKind.Null) doc["number"] = BsonNull.Value;
            else if (shirt.ValueKind == JsonValueKind.Number && shirt.TryGetInt32(out int n) && n is >= 1 and <= 99) doc["number"] = n;
            else return (null, "Nieprawidłowy numer koszulki.");
        }
        if (kind == "injuries")
        {
            int type = Index(body.GetProperty("type"), Injuries);
            var desc = body.GetProperty("description");
            if (type < 0 || desc.ValueKind != JsonValueKind.String || desc.GetString()!.Length > 1000) return (null, "Nieprawidłowy rodzaj lub opis kontuzji.");
            doc["id_injury_type"] = type; doc["description"] = desc.GetString()!.Trim();
        }
        if (kind == "employments")
        {
            int role = Index(body.GetProperty("role"), Roles);
            if (role < 0) return (null, "Nieprawidłowa rola trenera.");
            doc["role"] = Roles[role];
        }
        if (kind is "contracts" or "transfers")
        {
            string key = kind == "contracts" ? "salary" : "amount";
            var money = body.GetProperty(key); var currency = body.GetProperty("currency");
            if (money.ValueKind == JsonValueKind.Null && currency.ValueKind == JsonValueKind.Null) { doc[key] = BsonNull.Value; doc["currency"] = BsonNull.Value; }
            else if (money.ValueKind == JsonValueKind.String && currency.ValueKind == JsonValueKind.String &&
                Regex.IsMatch(money.GetString()!, @"^\d{1,10}\.\d{2}$") &&
                decimal.TryParse(money.GetString(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) &&
                currency.GetString() is "PLN" or "EUR")
            { doc[key] = new BsonDecimal128(amount); doc["currency"] = currency.GetString(); }
            else return (null, "Kwota i waluta są nieprawidłowe.");
        }
        return (doc, null);
    }

    private static int Index(JsonElement v, string[] values) => v.ValueKind == JsonValueKind.String ? Array.IndexOf(values, v.GetString()) : -1;
    private static async Task<bool> HasDependentMatch(IMongoDatabase db, ObjectId playerId, BsonDocument contract)
    {
        var dates = new BsonDocument("$gte", contract["date_from"]);
        if (!contract["date_to"].IsBsonNull)
            dates["$lt"] = contract["date_to"].ToUniversalTime().AddDays(1);
        var filter = new BsonDocument
        {
            { "game_date", dates },
            { "lineup", new BsonDocument("$elemMatch", new BsonDocument { { "id_player", playerId }, { "id_team", contract["id_team"] } }) }
        };
        return await db.GetCollection<BsonDocument>("matches").Find(filter).Limit(1).AnyAsync();
    }
    private static bool Overlap(BsonArray existing, BsonDocument candidate, ObjectId? except)
    {
        var start = candidate["date_from"].ToUniversalTime();
        var end = candidate["date_to"].IsBsonNull ? DateTime.MaxValue : candidate["date_to"].ToUniversalTime();
        return existing.Select(x => x.AsBsonDocument).Any(x =>
            (except is null || x["id"].AsObjectId != except) &&
            x["date_from"].ToUniversalTime() <= end &&
            (x["date_to"].IsBsonNull || x["date_to"].ToUniversalTime() >= start));
    }

    private static Dictionary<string, object?> Present(string kind, ObjectId parent, BsonDocument d)
    {
        var result = new Dictionary<string, object?> { ["id"] = d["id"].AsObjectId.ToString(), [kind == "employments" ? "coachId" : "playerId"] = parent.ToString() };
        string date(BsonValue v) => v.ToUniversalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (kind is "contracts" or "employments") result["teamId"] = d["id_team"].AsObjectId.ToString();
        if (kind == "transfers")
        {
            result["fromTeamId"] = d["id_team_from"].AsObjectId.ToString(); result["toTeamId"] = d["id_team_to"].AsObjectId.ToString();
            result["transferDate"] = date(d["transfer_date"]);
        }
        else { result["startDate"] = date(d["date_from"]); result["endDate"] = d["date_to"].IsBsonNull ? null : date(d["date_to"]); }
        if (kind == "contracts") { result["position"] = Positions.ElementAtOrDefault(d["id_position"].AsInt32) ?? "other"; result["shirtNumber"] = d["number"].IsBsonNull ? null : d["number"].AsInt32; }
        if (kind == "injuries") { result["type"] = Injuries.ElementAtOrDefault(d["id_injury_type"].AsInt32) ?? "other"; result["description"] = d["description"].AsString; }
        if (kind == "employments") result["role"] = d["role"].AsString;
        if (kind is "contracts" or "transfers")
        {
            var key = kind == "contracts" ? "salary" : "amount";
            result[key] = d[key].IsBsonNull ? null : Decimal128.ToDecimal(d[key].AsDecimal128).ToString("0.00", CultureInfo.InvariantCulture);
            result["currency"] = d.GetValue("currency", BsonNull.Value).IsBsonNull ? null : d["currency"].AsString;
        }
        return result;
    }

    private static IResult Bad(string message) => Results.Json(new { code = "validation_error", message, errors = new { } }, statusCode: 400);
    private static IResult Missing() => Results.Json(new { code = "not_found", message = "Nie znaleziono rekordu.", errors = new { } }, statusCode: 404);
    private static IResult Conflict(string message) => Results.Json(new { code = "conflict", message, errors = new { } }, statusCode: 409);
}

