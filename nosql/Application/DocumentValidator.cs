using System.Text.Json;
using MongoDB.Bson;
using MongoDB.Driver;
using Football.Mongo.Infrastructure.Mongo;

namespace Football.Mongo.Application;

internal static class DocumentValidator
{
    public static async Task<(BsonDocument? Document, string? Error)> ParseAndValidate(IMongoDatabase db, string collection, JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object) return (null, "Oczekiwano obiektu JSON.");
        var schema = FootballSchema.Build()[collection]["$jsonSchema"]["properties"].AsBsonDocument;
        var doc = new BsonDocument();
        foreach (var property in body.EnumerateObject())
        {
            if (property.Name == "_id" || !schema.Contains(property.Name)) return (null, $"Nieznane pole: {property.Name}");
            try { doc.Add(property.Name, ConvertValue(property.Value, schema[property.Name].AsBsonDocument)); }
            catch (Exception ex) when (ex is FormatException or InvalidOperationException or ArgumentException or OverflowException)
            { return (null, $"Nieprawidłowa wartość pola {property.Name}."); }
        }
        foreach (var field in schema.Names.Where(n => n != "_id"))
            if (!doc.Contains(field)) return (null, $"Brak pola {field}.");
        if (doc.TryGetValue("name", out var name) && name.IsString && string.IsNullOrWhiteSpace(name.AsString))
            return (null, "Nazwa nie może być pusta.");
        if (CollectionDefinitions.References.TryGetValue(collection, out var refs))
            foreach (var (field, target) in refs)
            {
                var ids = doc[field].IsBsonArray ? doc[field].AsBsonArray : new BsonArray { doc[field] };
                foreach (var id in ids)
                    if (!id.IsBsonNull && !await db.GetCollection<BsonDocument>(target).Find(new BsonDocument("_id", id)).Limit(1).AnyAsync())
                        return (null, $"Nie istnieje wskazany rekord w {target}.");
            }
        return (doc, null);
    }

    private static BsonValue ConvertValue(JsonElement value, BsonDocument schema)
    {
        var typeSpec = schema["bsonType"];
        if (value.ValueKind == JsonValueKind.Null && typeSpec.IsBsonArray && typeSpec.AsBsonArray.Contains("null")) return BsonNull.Value;
        string type = typeSpec.IsBsonArray ? typeSpec.AsBsonArray.First(v => v.AsString != "null").AsString : typeSpec.AsString;
        return type switch
        {
            "string" => new BsonString(value.GetString() ?? throw new FormatException()),
            "int" => new BsonInt32(value.GetInt32()),
            "objectId" => new BsonObjectId(ObjectId.Parse(value.GetString())),
            "date" => new BsonDateTime(DateTime.Parse(value.GetString()!, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal)),
            "array" => new BsonArray(value.EnumerateArray().Select(v => ConvertValue(v, schema["items"].AsBsonDocument))),
            "object" => ConvertObject(value, schema),
            _ => throw new FormatException()
        };
    }
    private static BsonDocument ConvertObject(JsonElement value, BsonDocument schema)
    {
        var result = new BsonDocument();
        var props = schema["properties"].AsBsonDocument;
        foreach (var prop in value.EnumerateObject())
        {
            if (!props.Contains(prop.Name)) throw new FormatException();
            result.Add(prop.Name, ConvertValue(prop.Value, props[prop.Name].AsBsonDocument));
        }
        return result;
    }
}
