using System.Text.Json;
using System.Text.RegularExpressions;
using Football.Mongo.Application;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Football.Mongo.Api;

internal static class V1Endpoints
{
    private static IResult Error(int status, string code, string message, object? errors = null) =>
        Results.Json(new { code, message, errors = errors ?? new Dictionary<string, string[]>() }, statusCode: status);
    private static IResult Invalid(Dictionary<string, string[]> errors) => Error(400, "validation_error", "Sprawdź wprowadzone dane.", errors);
    private static IResult Missing() => Error(404, "not_found", "Nie znaleziono rekordu.");
    private static IResult Conflict(string message) => Error(409, "in_use", message);

    public static void MapV1(WebApplication app, IMongoDatabase db)
    {
        app.MapGet("/api/v1/info", async () =>
        {
            await db.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1));
            return Results.Ok(new { database = "mongodb", apiVersion = "v1" });
        });
        app.MapGet("/api/v1/{resource}", async (HttpRequest req, string resource) =>
        {
            if (!V1Resources.All.TryGetValue(resource, out var spec)) return Missing();
            int page = 1, size = 20;
            var query = req.Query;
            if ((query.ContainsKey("page") && (!int.TryParse(query["page"], out page) || page < 1 || page > 100000)) ||
                (query.ContainsKey("pageSize") && (!int.TryParse(query["pageSize"], out size) || size < 1 || size > 100)))
                return Invalid(new() { ["page"] = ["Nieprawidłowe stronicowanie."] });
            var sort = query["sort"].FirstOrDefault() ?? spec.Sort[0];
            var direction = query["direction"].FirstOrDefault() ?? "asc";
            if (!spec.Sort.Contains(sort) || (direction != "asc" && direction != "desc"))
                return Invalid(new() { ["sort"] = ["Nieprawidłowe sortowanie."] });
            var permitted = spec.Filters.Concat(["page", "pageSize", "sort", "direction", "search"]).ToHashSet();
            if (query.Keys.Any(k => !permitted.Contains(k)))
                return Invalid(new() { ["query"] = ["Nieznany parametr."] });
            var search = query["search"].FirstOrDefault();
            if (search?.Length > 100) return Invalid(new() { ["search"] = ["Zbyt długie wyszukiwanie."] });
            var filters = new List<FilterDefinition<BsonDocument>>();
            var builder = Builders<BsonDocument>.Filter;
            if (!string.IsNullOrWhiteSpace(search))
                filters.Add(builder.Or(spec.Search.Select(name => builder.Regex(spec.Fields.Single(f => f.Api == name).Db, new BsonRegularExpression(Regex.Escape(search), "i")))));
            foreach (var filter in spec.Filters)
            {
                var value = query[filter].FirstOrDefault();
                if (string.IsNullOrEmpty(value)) continue;
                if (!ObjectId.TryParse(value, out var id)) return Invalid(new() { [filter] = ["Nieprawidłowy identyfikator."] });
                if (filter == "leagueId")
                {
                    var league = await db.GetCollection<BsonDocument>("leagues").Find(new BsonDocument("_id", id)).FirstOrDefaultAsync();
                    var teams = league?.GetValue("teams", new BsonArray()).AsBsonArray ?? [];
                    filters.Add(builder.In("_id", teams));
                }
                else if (filter == "teamId")
                {
                    var now = DateTime.UtcNow.Date;
                    var field = resource == "players" ? "contracts" : "teams";
                    filters.Add(builder.ElemMatch<BsonValue>(field, new BsonDocument { { "id_team", id }, { "date_from", new BsonDocument("$lte", now) }, { "$or", new BsonArray { new BsonDocument("date_to", BsonNull.Value), new BsonDocument("date_to", new BsonDocument("$gte", now)) } } }));
                }
                else filters.Add(builder.Eq(spec.Fields.Single(f => f.Api == filter).Db, id));
            }
            var filterDef = filters.Count == 0 ? builder.Empty : builder.And(filters);
            var col = db.GetCollection<BsonDocument>(spec.Collection);
            var sortDb = spec.Fields.Single(f => f.Api == sort).Db;
            var sortDef = direction == "desc" ? Builders<BsonDocument>.Sort.Descending(sortDb).Ascending("_id") : Builders<BsonDocument>.Sort.Ascending(sortDb).Ascending("_id");
            var total = await col.CountDocumentsAsync(filterDef);
            var items = await col.Find(filterDef).Sort(sortDef).Skip((page - 1) * size).Limit(size).ToListAsync();
            return Results.Ok(new { items = items.Select(d => V1Resources.Present(spec, d)), page, pageSize = size, total });
        });
        app.MapGet("/api/v1/{resource}/{id}", async (string resource, string id) =>
        {
            if (!V1Resources.All.TryGetValue(resource, out var spec)) return Missing();
            if (!ObjectId.TryParse(id, out var oid)) return Invalid(new() { ["id"] = ["Nieprawidłowy identyfikator."] });
            var doc = await db.GetCollection<BsonDocument>(spec.Collection).Find(new BsonDocument("_id", oid)).FirstOrDefaultAsync();
            return doc is null ? Missing() : Results.Ok(V1Resources.Present(spec, doc));
        });
        app.MapPost("/api/v1/{resource}", async (HttpRequest request, string resource, JsonElement body) =>
        {
            if (!V1Resources.All.TryGetValue(resource, out var spec)) return Missing();
            var parsed = V1Resources.Parse(spec, body);
            if (parsed.Document is null) return Invalid(parsed.Errors);
            var errors = await CheckReferences(db, spec, parsed.Document);
            if (errors.Count != 0) return Invalid(errors);
            var doc = parsed.Document;
            doc["_id"] = ObjectId.GenerateNewId();
            V1Resources.InitializeEmbedded(spec, doc);
            await db.GetCollection<BsonDocument>(spec.Collection).InsertOneAsync(doc);
            var prefix = request.Headers["X-Forwarded-Prefix"].FirstOrDefault();
            // The prefix is a route supplied by the local development proxy.
            if (prefix != null && !Regex.IsMatch(prefix, "^/db/(mongodb|relational|object-relational)$")) prefix = null;
            return Results.Created($"{prefix}/api/v1/{resource}/{doc["_id"]}", V1Resources.Present(spec, doc));
        });
        app.MapPut("/api/v1/{resource}/{id}", async (string resource, string id, JsonElement body) =>
        {
            if (!V1Resources.All.TryGetValue(resource, out var spec)) return Missing();
            if (!ObjectId.TryParse(id, out var oid)) return Invalid(new() { ["id"] = ["Nieprawidłowy identyfikator."] });
            var parsed = V1Resources.Parse(spec, body);
            if (parsed.Document is null) return Invalid(parsed.Errors);
            var errors = await CheckReferences(db, spec, parsed.Document);
            if (errors.Count != 0) return Invalid(errors);
            if (resource == "leagues" && await db.GetCollection<BsonDocument>("matches").Find(new BsonDocument("id_league", oid)).Limit(1).AnyAsync())
                return Conflict("Nie można zmienić ligi, do której przypisano mecze.");
            var updates = parsed.Document.Select(e => Builders<BsonDocument>.Update.Set(e.Name, e.Value));
            var col = db.GetCollection<BsonDocument>(spec.Collection);
            var doc = await col.FindOneAndUpdateAsync(new BsonDocument("_id", oid), Builders<BsonDocument>.Update.Combine(updates),
                new FindOneAndUpdateOptions<BsonDocument> { ReturnDocument = ReturnDocument.After });
            return doc is null ? Missing() : Results.Ok(V1Resources.Present(spec, doc));
        });
        app.MapDelete("/api/v1/{resource}/{id}", async (string resource, string id) =>
        {
            if (!V1Resources.All.TryGetValue(resource, out var spec)) return Missing();
            if (!ObjectId.TryParse(id, out var oid)) return Invalid(new() { ["id"] = ["Nieprawidłowy identyfikator."] });
            var col = db.GetCollection<BsonDocument>(spec.Collection);
            var existing = await col.Find(new BsonDocument("_id", oid)).FirstOrDefaultAsync();
            if (existing is null) return Missing();
            if (spec.Collection == "leagues" && (existing["round"].AsBsonArray.Count > 0 || existing["teams"].AsBsonArray.Count > 0) ||
                spec.Collection == "players" && new[] { "contracts", "transfers", "injuries" }.Any(n => existing[n].AsBsonArray.Count > 0) ||
                spec.Collection == "coaches" && existing["teams"].AsBsonArray.Count > 0)
                return Conflict("Rekord zawiera powiązane dane.");
            foreach (var (source, fields) in CollectionDefinitions.AllReferences())
                foreach (var (field, target) in fields)
                    if (target == spec.Collection && await db.GetCollection<BsonDocument>(source).Find(Builders<BsonDocument>.Filter.Eq(field, oid)).Limit(1).AnyAsync())
                        return Conflict("Rekord jest używany przez inne dane.");
            var deleted = await col.DeleteOneAsync(new BsonDocument("_id", oid));
            return deleted.DeletedCount == 0 ? Missing() : Results.NoContent();
        });
    }

    private static async Task<Dictionary<string, string[]>> CheckReferences(IMongoDatabase db, ResourceSpec spec, BsonDocument doc)
    {
        var errors = new Dictionary<string, string[]>();
        foreach (var f in spec.Fields.Where(f => f.Ref != null))
            if (!doc[f.Db].IsBsonNull && !await db.GetCollection<BsonDocument>(f.Ref).Find(new BsonDocument("_id", doc[f.Db])).Limit(1).AnyAsync())
                errors[f.Api] = ["Wskazany rekord nie istnieje."];
        return errors;
    }

    public static async Task WriteError(HttpContext ctx, int status, string code, string message)
    {
        ctx.Response.StatusCode = status;
        await ctx.Response.WriteAsJsonAsync(new { code, message, errors = new Dictionary<string, string[]>() });
    }
}
