using System.Text.Json;
using Football.Mongo.Application;
using Football.Mongo.Infrastructure.Mongo;
using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Driver;

namespace Football.Mongo.Api;

internal static class FootballApi
{
    public static async Task Run(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        var settings = MongoClientSettings.FromConnectionString(Environment.GetEnvironmentVariable("MONGODB_URI") ?? "mongodb://127.0.0.1:27017");
        settings.ServerSelectionTimeout = TimeSpan.FromSeconds(2);
        var client = new MongoClient(settings);
        var db = client.GetDatabase(Environment.GetEnvironmentVariable("MONGODB_DATABASE") ?? "football");
        var store = new MongoDocumentStore(db);
        var app = builder.Build();
        app.Use(async (context, next) =>
        {
            try { await next(); }
            catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
            { await Error(context, 409, "Rekord o tych danych już istnieje."); }
            catch (MongoWriteException ex) when (ex.WriteError.Code == 121)
            { await Error(context, 400, "Dokument nie spełnia wymagań schematu."); }
            catch (MongoException ex)
            { app.Logger.LogError(ex, "Błąd MongoDB"); await Error(context, 503, "Baza danych jest niedostępna lub operacja się nie powiodła."); }
        });

        app.Use(async (context, next) =>
        {
            if (!context.Request.Path.StartsWithSegments("/api/v1")) { await next(); return; }
            var prefix = context.Request.Headers["X-Forwarded-Prefix"].FirstOrDefault();
            if (prefix is "/db/mongodb" or "/db/relational" or "/db/object-relational")
            {
                context.Response.OnStarting(() =>
                {
                    var location = context.Response.Headers.Location.ToString();
                    if (location.StartsWith("/api/v1/", StringComparison.Ordinal))
                        context.Response.Headers.Location = prefix + location;
                    return Task.CompletedTask;
                });
            }
            try { await next(); }
            catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
            { await V1Endpoints.WriteError(context, 409, "duplicate", "Rekord o tych danych już istnieje."); }
            catch (MongoWriteException ex) when (ex.WriteError.Code == 121)
            { await V1Endpoints.WriteError(context, 400, "validation_error", "Dokument nie spełnia wymagań schematu."); }
            catch (MongoException)
            { app.Logger.LogError("Operacja MongoDB zakończyła się błędem."); await V1Endpoints.WriteError(context, 503, "database_unavailable", "Baza danych jest niedostępna lub operacja się nie powiodła."); }
            catch (TimeoutException)
            { app.Logger.LogError("Przekroczono czas oczekiwania na MongoDB."); await V1Endpoints.WriteError(context, 503, "database_unavailable", "Baza danych jest niedostępna."); }
            catch (BadHttpRequestException)
            { await V1Endpoints.WriteError(context, 400, "validation_error", "Nieprawidłowa treść żądania."); }
        });
        V1Endpoints.MapV1(app, db);
        LeagueEndpoints.Map(app, db);
        LeagueReports.Map(app, db);
        MatchEndpoints.Map(app, db);
        HistoryEndpoints.Map(app, db);
        MatchDetails.Map(app, db);
        PlayerStatistics.Map(app, db);

        app.MapGet("/api/{collection}", async (string collection, string? search, string? sort, string? direction, int? page, int? pageSize) =>
        {
            if (!Allowed(collection)) return Results.NotFound();
            int p = page ?? 1, size = pageSize ?? 20;
            if (p < 1 || size is < 1 or > 100 || p > 100000 || (sort != null && sort != "name") ||
                (direction != null && direction != "asc" && direction != "desc") || search?.Length > 100)
                return Results.BadRequest(new { error = "Nieprawidłowe parametry wyszukiwania lub stronicowania." });
            var col = store.Collection(collection);
            FilterDefinition<BsonDocument> filter = FilterDefinition<BsonDocument>.Empty;
            if (!string.IsNullOrWhiteSpace(search))
                filter = Builders<BsonDocument>.Filter.Regex("name", new BsonRegularExpression(Regex.Escape(search), "i"));
            var order = direction == "desc" ? Builders<BsonDocument>.Sort.Descending("name").Ascending("_id")
                : Builders<BsonDocument>.Sort.Ascending("name").Ascending("_id");
            var total = await col.CountDocumentsAsync(filter);
            var items = await col.Find(filter).Sort(order).Skip((p - 1) * size).Limit(size).ToListAsync();
            return Results.Ok(new { items = items.Select(Json), page = p, pageSize = size, total });
        });
        app.MapGet("/api/{collection}/{id}", async (string collection, string id) =>
        {
            if (!Allowed(collection)) return Results.NotFound();
            if (!ObjectId.TryParse(id, out var objectId)) return Results.BadRequest(new { error = "Nieprawidłowy identyfikator." });
            var doc = await store.Find(collection, objectId);
            return doc is null ? Results.NotFound() : Results.Ok(Json(doc));
        });
        app.MapPost("/api/{collection}", async (string collection, JsonElement body) =>
        {
            if (!Allowed(collection)) return Results.NotFound();
            var parsed = await DocumentValidator.ParseAndValidate(db, collection, body);
            if (parsed.Error != null) return Results.BadRequest(new { error = parsed.Error });
            var doc = parsed.Document!;
            doc.InsertAt(0, new BsonElement("_id", ObjectId.GenerateNewId()));
            try { await store.Insert(collection, doc); }
            catch (MongoWriteException ex) when (ex.WriteError.Code == 121) { return Results.BadRequest(new { error = "Dokument nie spełnia wymagań schematu." }); }
            return Results.Created($"/api/{collection}/{doc["_id"]}", Json(doc));
        });
        app.MapPut("/api/{collection}/{id}", async (string collection, string id, JsonElement body) =>
        {
            if (!Allowed(collection)) return Results.NotFound();
            if (!ObjectId.TryParse(id, out var objectId)) return Results.BadRequest(new { error = "Nieprawidłowy identyfikator." });
            if (collection == "leagues" && await store.Exists("matches", "id_league", objectId))
                return Results.Conflict(new { error = "Nie można zmienić ligi, do której przypisano mecze." });
            var parsed = await DocumentValidator.ParseAndValidate(db, collection, body);
            if (parsed.Error != null) return Results.BadRequest(new { error = parsed.Error });
            parsed.Document!.InsertAt(0, new BsonElement("_id", objectId));
            var found = await store.Replace(collection, objectId, parsed.Document);
            return !found ? Results.NotFound() : Results.Ok(Json(parsed.Document));
        });
        app.MapDelete("/api/{collection}/{id}", async (string collection, string id) =>
        {
            if (!Allowed(collection)) return Results.NotFound();
            if (!ObjectId.TryParse(id, out var objectId)) return Results.BadRequest(new { error = "Nieprawidłowy identyfikator." });
            foreach (var (source, fields) in CollectionDefinitions.AllReferences())
                foreach (var (field, target) in fields)
                    if (target == collection && await store.Exists(source, field, objectId))
                        return Results.Conflict(new { error = "Rekord jest używany przez inne dane." });
            var deleted = await store.Delete(collection, objectId);
            return !deleted ? Results.NotFound() : Results.NoContent();
        });
        await app.RunAsync();
    }

    private static bool Allowed(string collection) => CollectionDefinitions.Collections.Contains(collection);
    private static JsonElement Json(BsonDocument doc) => JsonSerializer.Deserialize<JsonElement>(doc.ToJson(new JsonWriterSettings { OutputMode = JsonOutputMode.RelaxedExtendedJson }));
    private static async Task Error(HttpContext ctx, int status, string message)
    { ctx.Response.StatusCode = status; await ctx.Response.WriteAsJsonAsync(new { error = message }); }


}
