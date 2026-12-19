using MongoDB.Bson;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Football.Mongo.Application;

internal sealed record Field(string Api, string Db, string Kind, bool Nullable = false, int Max = 150, string? Ref = null);
internal sealed record ResourceSpec(string Collection, Field[] Fields, string[] Search, string[] Sort, string[] Filters);

internal static class V1Resources
{
    private static Field Text(string api, string db, int max = 150) => new(api, db, "text", Max: max);
    private static Field Id(string api, string db, string target, bool nullable = false) => new(api, db, "id", nullable, Ref: target);
    private static Field Num(string api, string db, bool nullable = false) => new(api, db, "int", nullable);
    private static Field Date(string api, string db) => new(api, db, "date");
    private static readonly Field Country = Id("countryId", "id_country", "countries");
    private static Field[] Person(bool birth) => birth
        ? [Text("firstName", "name", 80), Text("lastName", "lastname", 80), Date("birthDate", "dateofbirth"), Country]
        : [Text("firstName", "name", 80), Text("lastName", "lastname", 80), Country];

    public static readonly Dictionary<string, ResourceSpec> All = new(StringComparer.Ordinal)
    {
        ["countries"] = new("countries", [Text("name", "name"), Text("isoCode", "iso_code", 2)], ["name", "isoCode"], ["name"], []),
        ["competitions"] = new("games", [Text("name", "name"), Country, Num("tier", "tier")], ["name"], ["name", "tier"], ["countryId"]),
        ["seasons"] = new("seasons", [Text("name", "name", 50), Date("startDate", "date_start"), Date("endDate", "date_end")], ["name"], ["name", "startDate"], []),
        ["leagues"] = new("leagues", [Id("competitionId", "id_game", "games"), Id("seasonId", "id_season", "seasons"), Text("name", "name")], ["name"], ["name"], ["competitionId", "seasonId"]),
        ["stadiums"] = new("stadiums", [Text("name", "name"), Text("city", "city", 100), Num("capacity", "capacity", true), Country], ["name", "city"], ["name", "city", "capacity"], ["countryId"]),
        ["teams"] = new("teams", [Text("name", "name"), Text("city", "city", 100), Num("foundedYear", "founded_year"), Country, Id("homeStadiumId", "id_home_stadion", "stadiums", true)], ["name", "city"], ["name", "city", "foundedYear"], ["countryId", "leagueId"]),
        ["players"] = new("players", Person(true), ["firstName", "lastName"], ["lastName", "firstName"], ["countryId", "teamId"]),
        ["coaches"] = new("coaches", Person(true), ["firstName", "lastName"], ["lastName", "firstName"], ["countryId", "teamId"]),
        ["referees"] = new("referees", Person(false), ["firstName", "lastName"], ["lastName", "firstName"], ["countryId"])
    };

    public static (BsonDocument? Document, Dictionary<string, string[]> Errors) Parse(ResourceSpec spec, JsonElement body)
    {
        var errors = new Dictionary<string, string[]>();
        var doc = new BsonDocument();
        void Fail(string field, string message) => errors[field] = [message];
        if (body.ValueKind != JsonValueKind.Object)
        {
            Fail("body", "Oczekiwano obiektu JSON.");
            return (null, errors);
        }
        foreach (var property in body.EnumerateObject())
            if (!spec.Fields.Any(f => f.Api == property.Name)) Fail(property.Name, "Nieznane pole.");
        foreach (var f in spec.Fields)
        {
            if (!body.TryGetProperty(f.Api, out var value)) { Fail(f.Api, "Pole jest wymagane."); continue; }
            if (value.ValueKind == JsonValueKind.Null && f.Nullable) { doc.Add(f.Db, BsonNull.Value); continue; }
            try
            {
                BsonValue converted;
                switch (f.Kind)
                {
                    case "text":
                        var text = value.GetString()?.Trim();
                        if (string.IsNullOrEmpty(text) || text.Length > f.Max) throw new FormatException();
                        if (f.Api == "isoCode")
                        {
                            text = text.ToUpperInvariant();
                            if (!Regex.IsMatch(text, "^[A-Z]{2}$")) throw new FormatException();
                        }
                        converted = text;
                        break;
                    case "id":
                        converted = new BsonObjectId(ObjectId.Parse(value.GetString()));
                        break;
                    case "int":
                        int number = value.GetInt32();
                        if (number < 1 || (f.Api == "foundedYear" && (number < 1800 || number > DateTime.UtcNow.Year))) throw new FormatException();
                        converted = number;
                        break;
                    case "date":
                        var str = value.GetString();
                        if (!DateOnly.TryParseExact(str, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) throw new FormatException();
                        if (f.Api == "birthDate" && date > DateOnly.FromDateTime(DateTime.UtcNow)) throw new FormatException();
                        converted = new BsonDateTime(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
                        break;
                    default: throw new FormatException();
                }
                doc.Add(f.Db, converted);
            }
            catch (Exception ex) when (ex is FormatException or InvalidOperationException or ArgumentException or OverflowException)
            { Fail(f.Api, "Nieprawidłowa wartość."); }
        }
        if (doc.Contains("date_start") && doc.Contains("date_end") && doc["date_end"].AsBsonDateTime.ToUniversalTime() < doc["date_start"].AsBsonDateTime.ToUniversalTime())
            Fail("endDate", "Data końcowa nie może być wcześniejsza od początkowej.");
        return (errors.Count == 0 ? doc : null, errors);
    }

    public static Dictionary<string, object?> Present(ResourceSpec spec, BsonDocument document)
    {
        var result = new Dictionary<string, object?> { ["id"] = document["_id"].AsObjectId.ToString() };
        foreach (var field in spec.Fields)
        {
            var value = document.GetValue(field.Db, BsonNull.Value);
            result[field.Api] = value.IsBsonNull ? null : field.Kind switch
            {
                "id" => value.AsObjectId.ToString(),
                "date" => value.ToUniversalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "int" => value.AsInt32,
                _ => value.AsString
            };
        }
        return result;
    }

    public static void InitializeEmbedded(ResourceSpec spec, BsonDocument doc)
    {
        if (spec.Collection == "leagues") { doc["round"] = new BsonArray(); doc["teams"] = new BsonArray(); }
        if (spec.Collection == "players") { doc["contracts"] = new BsonArray(); doc["transfers"] = new BsonArray(); doc["injuries"] = new BsonArray(); }
        if (spec.Collection == "coaches") doc["teams"] = new BsonArray();
    }
}
