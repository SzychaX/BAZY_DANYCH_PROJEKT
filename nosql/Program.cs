using MongoDB.Bson;
using MongoDB.Driver;

var schemas = FootballSchema.Build();
if (args is ["--preview"])
{
    Console.WriteLine(schemas.ToJson(new MongoDB.Bson.IO.JsonWriterSettings { Indent = true }));
    return;
}

using var client = new MongoClient(Environment.GetEnvironmentVariable("MONGODB_URI")
    ?? "mongodb://127.0.0.1:27017");
var db = client.GetDatabase(Environment.GetEnvironmentVariable("MONGODB_DATABASE") ?? "football");
using var cursor = await db.ListCollectionNamesAsync();
var existing = (await cursor.ToListAsync()).ToHashSet();
foreach (var entry in schemas)
{
    var command = new BsonDocument
    {
        { existing.Contains(entry.Name) ? "collMod" : "create", entry.Name },
        { "validator", entry.Value },
        { "validationLevel", "strict" },
        { "validationAction", "error" }
    };
    await db.RunCommandAsync<BsonDocument>(command);
    Console.WriteLine(entry.Name);
}

await Index("countries", true, "iso_code");
await Index("leagues", true, "id_game", "id_season");
await Index("matches", false, "id_league", "id_round");
await Index("players", false, "contracts.id_team");
await Index("coaches", false, "teams.id_team");

async Task Index(string collection, bool unique, params string[] fields)
{
    var keys = new BsonDocument();
    foreach (var field in fields) keys.Add(field, 1);
    await db.GetCollection<BsonDocument>(collection).Indexes.CreateOneAsync(
        new CreateIndexModel<BsonDocument>(keys, new CreateIndexOptions { Unique = unique }));
}