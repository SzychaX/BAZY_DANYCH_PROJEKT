using Football.Mongo.Api;
using Football.Mongo.Infrastructure.Mongo;
using MongoDB.Bson;
using MongoDB.Driver;

if (args is not ["--preview"] and not ["--init"])
{
    await FootballApi.Run(args);
    return;
}

var schemas = FootballSchema.Build();
if (args is ["--preview"])
{
    Console.WriteLine(schemas.ToJson(new MongoDB.Bson.IO.JsonWriterSettings { Indent = true }));
    return;
}

await MongoInitializer.Initialize(schemas);
