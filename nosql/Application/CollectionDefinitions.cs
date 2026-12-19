namespace Football.Mongo.Application;

internal static class CollectionDefinitions
{
    public static readonly string[] Collections = ["countries", "games", "seasons", "leagues", "stadiums", "teams"];
    public static readonly Dictionary<string, Dictionary<string, string>> References = new()
    {
        ["games"] = new() { ["id_country"] = "countries" },
        ["stadiums"] = new() { ["id_country"] = "countries" },
        ["teams"] = new() { ["id_country"] = "countries", ["id_home_stadion"] = "stadiums" },
        ["leagues"] = new() { ["id_game"] = "games", ["id_season"] = "seasons", ["teams"] = "teams" }
    };
    public static Dictionary<string, Dictionary<string, string>> AllReferences()
    {
        var refs = References.ToDictionary(x => x.Key, x => new Dictionary<string, string>(x.Value));
        refs["players"] = new() { ["id_country"] = "countries", ["contracts.id_team"] = "teams", ["transfers.id_team_from"] = "teams", ["transfers.id_team_to"] = "teams" };
        refs["coaches"] = new() { ["id_country"] = "countries", ["teams.id_team"] = "teams" };
        refs["referees"] = new() { ["id_country"] = "countries" };
        refs["matches"] = new() { ["id_league"] = "leagues", ["id_stadium"] = "stadiums", ["id_host"] = "teams", ["id_guest"] = "teams", ["lineup.id_team"] = "teams", ["substitutions.id_team"] = "teams", ["incident.id_team"] = "teams", ["referees"] = "referees", ["lineup.id_player"] = "players", ["substitutions.id_player_in"] = "players", ["substitutions.id_player_out"] = "players", ["incident.id_player"] = "players", ["incident.id_assist"] = "players" };
        return refs;
    }

}
