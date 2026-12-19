using System.Text.Json;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Football.Mongo.Api;

internal static class LeagueEndpoints
{
    private static IResult Error(int status, string code, string message) =>
        Results.Json(new { code, message, errors = new Dictionary<string, string[]>() }, statusCode: status);
    private static IResult Bad(string message) => Error(400, "validation_error", message);
    private static IResult Missing() => Error(404, "not_found", "Nie znaleziono rekordu.");
    private static IResult Conflict(string message) => Error(409, "in_use", message);
    private static object Round(BsonDocument r, ObjectId leagueId) => new { id = r["id"].AsObjectId.ToString(), leagueId = leagueId.ToString(), number = r["number"].AsInt32 };

    public static void Map(WebApplication app, IMongoDatabase db)
    {
        var leagues = db.GetCollection<BsonDocument>("leagues");
        var teams = db.GetCollection<BsonDocument>("teams");
        var matches = db.GetCollection<BsonDocument>("matches");

        app.MapGet("/api/v1/leagues/{leagueId}/teams", async (string leagueId) =>
        {
            if (!ObjectId.TryParse(leagueId, out var lid)) return Bad("Nieprawidłowy identyfikator.");
            var league = await leagues.Find(new BsonDocument("_id", lid)).FirstOrDefaultAsync();
            if (league is null) return Missing();
            var docs = await teams.Find(Builders<BsonDocument>.Filter.In("_id", league["teams"].AsBsonArray)).ToListAsync();
            var spec = Football.Mongo.Application.V1Resources.All["teams"];
            return Results.Ok(new { items = docs.Select(d => Football.Mongo.Application.V1Resources.Present(spec, d)) });
        });
        app.MapPost("/api/v1/leagues/{leagueId}/teams", async (string leagueId, JsonElement body) =>
        {
            if (!ObjectId.TryParse(leagueId, out var lid) || body.ValueKind != JsonValueKind.Object ||
                !body.TryGetProperty("teamId", out var value) || value.ValueKind != JsonValueKind.String ||
                !ObjectId.TryParse(value.GetString(), out var tid) || body.EnumerateObject().Count() != 1)
                return Bad("Nieprawidłowe dane.");
            if (!await teams.Find(new BsonDocument("_id", tid)).AnyAsync()) return Bad("Drużyna nie istnieje.");
            var filter = Builders<BsonDocument>.Filter.And(Builders<BsonDocument>.Filter.Eq("_id", lid), Builders<BsonDocument>.Filter.Ne("teams", tid));
            var changed = await leagues.UpdateOneAsync(filter, Builders<BsonDocument>.Update.Push("teams", tid));
            if (changed.ModifiedCount == 0)
                return await leagues.Find(new BsonDocument("_id", lid)).AnyAsync() ? Conflict("Drużyna już uczestniczy w lidze.") : Missing();
            var doc = await teams.Find(new BsonDocument("_id", tid)).FirstAsync();
            return Results.Created($"/api/v1/leagues/{lid}/teams/{tid}", Football.Mongo.Application.V1Resources.Present(Football.Mongo.Application.V1Resources.All["teams"], doc));
        });
        app.MapDelete("/api/v1/leagues/{leagueId}/teams/{teamId}", async (string leagueId, string teamId) =>
        {
            if (!ObjectId.TryParse(leagueId, out var lid) || !ObjectId.TryParse(teamId, out var tid)) return Bad("Nieprawidłowy identyfikator.");
            if (await matches.Find(new BsonDocument { { "id_league", lid }, { "$or", new BsonArray { new BsonDocument("id_host", tid), new BsonDocument("id_guest", tid) } } }).Limit(1).AnyAsync())
                return Conflict("Drużyna ma mecze w tej lidze.");
            var changed = await leagues.UpdateOneAsync(new BsonDocument { { "_id", lid }, { "teams", tid } }, Builders<BsonDocument>.Update.Pull("teams", tid));
            return changed.ModifiedCount == 0 ? Missing() : Results.NoContent();
        });
        app.MapGet("/api/v1/leagues/{leagueId}/rounds", async (string leagueId) =>
        {
            if (!ObjectId.TryParse(leagueId, out var lid)) return Bad("Nieprawidłowy identyfikator.");
            var league = await leagues.Find(new BsonDocument("_id", lid)).FirstOrDefaultAsync();
            return league is null ? Missing() : Results.Ok(new { items = league["round"].AsBsonArray.Select(x => Round(x.AsBsonDocument, lid)).ToArray() });
        });
        app.MapGet("/api/v1/leagues/{leagueId}/rounds/{roundId}", async (string leagueId, string roundId) =>
        {
            if (!ObjectId.TryParse(leagueId, out var lid) || !ObjectId.TryParse(roundId, out var rid)) return Bad("Nieprawidłowy identyfikator.");
            var league = await leagues.Find(new BsonDocument("_id", lid)).FirstOrDefaultAsync();
            var round = league?["round"].AsBsonArray.Select(x => x.AsBsonDocument).FirstOrDefault(x => x["id"].AsObjectId == rid);
            return round is null ? Missing() : Results.Ok(Round(round, lid));
        });
        app.MapPost("/api/v1/leagues/{leagueId}/rounds", async (HttpRequest request, string leagueId, JsonElement body) =>
        {
            if (!ObjectId.TryParse(leagueId, out var lid) || !GetNumber(body, out var number)) return Bad("Nieprawidłowy numer kolejki.");
            var rid = ObjectId.GenerateNewId();
            var filter = new BsonDocument { { "_id", lid }, { "round.number", new BsonDocument("$ne", number) } };
            var result = await leagues.UpdateOneAsync(filter, Builders<BsonDocument>.Update.Push("round", new BsonDocument { { "id", rid }, { "number", number } }));
            if (result.ModifiedCount == 0)
                return await leagues.Find(new BsonDocument("_id", lid)).AnyAsync() ? Conflict("Numer kolejki jest już używany.") : Missing();
            return Results.Created($"/api/v1/leagues/{lid}/rounds/{rid}", new { id = rid.ToString(), leagueId = lid.ToString(), number });
        });
        app.MapPut("/api/v1/leagues/{leagueId}/rounds/{roundId}", async (string leagueId, string roundId, JsonElement body) =>
        {
            if (!ObjectId.TryParse(leagueId, out var lid) || !ObjectId.TryParse(roundId, out var rid) || !GetNumber(body, out var number)) return Bad("Nieprawidłowe dane.");
            var league = await leagues.Find(new BsonDocument("_id", lid)).FirstOrDefaultAsync();
            var rounds = league?["round"].AsBsonArray;
            if (rounds is null || !rounds.Any(r => r["id"].AsObjectId == rid)) return Missing();
            if (rounds.Any(r => r["id"].AsObjectId != rid && r["number"].AsInt32 == number)) return Conflict("Numer kolejki jest już używany.");
            var filter = new BsonDocument { { "_id", lid }, { "round.id", rid }, { "round.number", new BsonDocument("$ne", number) } };
            if (rounds.Any(r => r["id"].AsObjectId == rid && r["number"].AsInt32 == number))
                return Results.Ok(new { id = rid.ToString(), leagueId = lid.ToString(), number });
            var changed = await leagues.UpdateOneAsync(filter, Builders<BsonDocument>.Update.Set("round.$.number", number));
            return changed.ModifiedCount == 0 ? Conflict("Numer kolejki jest już używany albo kolejka została usunięta.") : Results.Ok(new { id = rid.ToString(), leagueId = lid.ToString(), number });
        });
        app.MapDelete("/api/v1/leagues/{leagueId}/rounds/{roundId}", async (string leagueId, string roundId) =>
        {
            if (!ObjectId.TryParse(leagueId, out var lid) || !ObjectId.TryParse(roundId, out var rid)) return Bad("Nieprawidłowy identyfikator.");
            if (await matches.Find(new BsonDocument { { "id_league", lid }, { "id_round", rid } }).Limit(1).AnyAsync()) return Conflict("Kolejka ma przypisane mecze.");
            var filter = new BsonDocument { { "_id", lid }, { "round.id", rid } };
            var update = new BsonDocument("$pull", new BsonDocument("round", new BsonDocument("id", rid)));
            var changed = await leagues.UpdateOneAsync(filter, update);
            return changed.ModifiedCount == 0 ? Missing() : Results.NoContent();
        });
    }

    private static bool GetNumber(JsonElement body, out int number)
    {
        number = 0;
        return body.ValueKind == JsonValueKind.Object && body.EnumerateObject().Count() == 1 &&
            body.TryGetProperty("number", out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out number) && number > 0;
    }
}
