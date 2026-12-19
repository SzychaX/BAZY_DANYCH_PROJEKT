using MongoDB.Bson;

namespace Football.Mongo.Infrastructure.Mongo;

internal static class FootballSchema
{
    private static BsonDocument Type(string name) => new("bsonType", name);
    private static BsonDocument Integer(int min) => Type("int").Add("minimum", min);
    private static BsonDocument Choice(params string[] values) => Type("string").Add("enum", new BsonArray(values));
    private static BsonDocument List(BsonDocument item) => Type("array").Add("items", item);
    private static BsonDocument Nullable(string name) => new("bsonType", new BsonArray { name, "null" });
    private static BsonDocument Time() => Object(("minute", Integer(0)), ("added", Integer(0)));

    private static BsonDocument Object(params (string Name, BsonDocument Rule)[] fields)
    {
        var properties = new BsonDocument();
        foreach (var (name, rule) in fields) properties.Add(name, rule);
        return Type("object")
            .Add("required", new BsonArray(properties.Names))
            .Add("properties", properties)
            .Add("additionalProperties", false);
    }

    private static BsonDocument History(params (string, BsonDocument)[] fields)
        => Type("array").Add("items", Object([("id", Type("objectId")), .. fields]));

    public static BsonDocument Build()
    {
        var schemas = new BsonDocument();
        var id = Type("objectId");
        var text = Type("string");
        var date = Type("date");
        var end = new BsonDocument("bsonType", new BsonArray { "date", "null" });
        var code = Type("int");

        void Collection(string name, params (string, BsonDocument)[] fields)
        {
            var schema = Object([("_id", id), .. fields]);
            schemas.Add(name, new BsonDocument("$jsonSchema", schema));
        }

        Collection("countries", ("name", text), ("iso_code", text));
        Collection("seasons", ("name", text), ("date_start", date), ("date_end", date));
        schemas["seasons"].AsBsonDocument.Add("$expr",
            new BsonDocument("$gte", new BsonArray { "$date_end", "$date_start" }));

        Collection("games", ("name", text), ("id_country", id), ("tier", Integer(1)));
        Collection("leagues", ("id_game", id), ("id_season", id), ("name", text),
            ("round", History(("number", Integer(1)))),
            ("teams", List(id).Add("uniqueItems", true)));
        // A unique multikey index does not detect duplicates within one league.
        var rounds = new BsonDocument("$cond", new BsonArray
            { new BsonDocument("$isArray", "$round"), "$round", new BsonArray() });
        var checks = new BsonArray();
        foreach (var field in new[] { "id", "number" })
        {
            var values = new BsonDocument("$map", new BsonDocument
                { { "input", rounds }, { "in", "$$this." + field } });
            var distinct = new BsonDocument("$setUnion", new BsonArray { values, new BsonArray() });
            checks.Add(new BsonDocument("$eq", new BsonArray
                { new BsonDocument("$size", rounds), new BsonDocument("$size", distinct) }));
        }
        schemas["leagues"].AsBsonDocument.Add("$expr", new BsonDocument("$and", checks));

        Collection("stadiums", ("name", text), ("city", text),
            ("capacity", new BsonDocument("bsonType", new BsonArray { "int", "null" }).Add("minimum", 1)), ("id_country", id));
        Collection("teams", ("name", text), ("city", text), ("founded_year", Integer(1800)),
            ("id_country", id), ("id_home_stadion", new BsonDocument("bsonType", new BsonArray { "objectId", "null" })));
        Collection("players", ("name", text), ("lastname", text), ("dateofbirth", date),
            ("id_country", id),
            ("contracts", History(("id_team", id), ("id_position", code),
                ("date_from", date), ("date_to", end), ("number", Nullable("int").Add("minimum", 1)),
                ("salary", Nullable("decimal").Add("minimum", 0)))),
            ("transfers", History(("id_team_from", id), ("id_team_to", id),
                ("transfer_date", date), ("amount", Nullable("decimal").Add("minimum", 0)))),
            ("injuries", History(("id_injury_type", code), ("date_from", date),
                ("date_to", end), ("description", text))));
        // Existing records without a currency remain readable until migrated.
        var playerProperties = schemas["players"]["$jsonSchema"]["properties"].AsBsonDocument;
        foreach (var field in new[] { "contracts", "transfers" })
            playerProperties[field]["items"]["properties"].AsBsonDocument.Add("currency", Nullable("string"));
        Collection("coaches", ("name", text), ("lastname", text), ("dateofbirth", date),
            ("id_country", id), ("teams", History(("id_team", id), ("date_from", date),
                ("date_to", end), ("role", text))));
        Collection("referees", ("name", text), ("lastname", text), ("id_country", id));
        Collection("matches", ("id_league", id), ("id_round", id), ("id_stadium", id),
            ("id_host", id), ("id_guest", id), ("referees", List(id).Add("uniqueItems", true)), ("game_date", date),
            ("result", Object(("host_score", Integer(0)), ("guest_score", Integer(0)))),
            ("status", Choice("zaplanowany", "w trakcie", "zakończony", "odwołany")),
            ("period_ends", List(Object(("period", Integer(1)), ("time", Time())))),
            ("lineup", History(("id_team", id), ("id_player", id), ("starting", Type("bool")))),
            ("substitutions", History(("id_team", id), ("id_player_out", id),
                ("id_player_in", id), ("period", Integer(1)), ("time", Time()))),
            ("incident", History(("type", Choice("gol", "karny", "samobój", "żółta", "czerwona")),
                ("id_team", id), ("id_player", id),
                ("id_assist", new BsonDocument("bsonType", new BsonArray { "objectId", "null" })),
                ("period", Integer(1)), ("time", Time()), ("description", text))));
        var matchProperties = schemas["matches"]["$jsonSchema"]["properties"].AsBsonDocument;
        foreach (var field in new[] { "substitutions", "incident" })
            matchProperties[field]["items"]["properties"].AsBsonDocument.Add("sequence", Integer(1));
        schemas["matches"].AsBsonDocument.Add("$expr",
            new BsonDocument("$ne", new BsonArray { "$id_host", "$id_guest" }));
        return schemas;
    }
}
