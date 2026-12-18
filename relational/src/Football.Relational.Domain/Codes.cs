namespace Football.Relational.Domain;

// Kody słownikowe z kontraktu API v1. W bazie są tabelami słownikowymi,
// a te listy służą do walidacji i do zasilenia słowników w migracji.

public static class Positions
{
    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>
    {
        ["goalkeeper"] = "Bramkarz",
        ["defender"] = "Obrońca",
        ["midfielder"] = "Pomocnik",
        ["forward"] = "Napastnik",
        ["other"] = "Inna",
    };
}

public static class InjuryTypes
{
    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>
    {
        ["fracture"] = "Złamanie",
        ["strain"] = "Naciągnięcie",
        ["sprain"] = "Skręcenie",
        ["other"] = "Inna",
    };
}

public static class CoachRoles
{
    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>
    {
        ["head_coach"] = "Pierwszy trener",
        ["assistant_coach"] = "Asystent",
        ["other"] = "Inna",
    };
}

public static class MatchStatuses
{
    public const string Scheduled = "scheduled";
    public const string InProgress = "in_progress";
    public const string Finished = "finished";
    public const string Cancelled = "cancelled";

    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>
    {
        [Scheduled] = "Zaplanowany",
        [InProgress] = "W trakcie",
        [Finished] = "Zakończony",
        [Cancelled] = "Odwołany",
    };
}

public static class EventTypes
{
    public const string Goal = "goal";
    public const string PenaltyGoal = "penalty_goal";
    public const string OwnGoal = "own_goal";
    public const string YellowCard = "yellow_card";
    public const string RedCard = "red_card";

    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>
    {
        [Goal] = "Bramka",
        [PenaltyGoal] = "Bramka z karnego",
        [OwnGoal] = "Bramka samobójcza",
        [YellowCard] = "Żółta kartka",
        [RedCard] = "Czerwona kartka",
    };

    /// <summary>Bramka zaliczana drużynie zawodnika (samobójcza idzie dla przeciwnika).</summary>
    public static bool IsScoredForOwnTeam(string type) => type is Goal or PenaltyGoal;

    public static bool AllowsAssist(string type) => type is Goal or PenaltyGoal;
}

public static class Currencies
{
    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>
    {
        ["PLN"] = "Złoty polski",
        ["EUR"] = "Euro",
    };
}
