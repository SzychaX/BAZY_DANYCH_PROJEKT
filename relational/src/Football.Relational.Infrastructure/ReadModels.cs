namespace Football.Relational.Infrastructure;

// Encje bez klucza odczytywane z widoków SQL.

public sealed class MatchScoreRow
{
    public long MatchId { get; set; }
    public int HostScore { get; set; }
    public int GuestScore { get; set; }
}

public sealed class StandingRow
{
    public long LeagueId { get; set; }
    public long TeamId { get; set; }
    public string TeamName { get; set; } = "";
    public int Played { get; set; }
    public int Won { get; set; }
    public int Drawn { get; set; }
    public int Lost { get; set; }
    public int GoalsFor { get; set; }
    public int GoalsAgainst { get; set; }
    public int GoalDifference { get; set; }
    public int Points { get; set; }
    public int Position { get; set; }
}

public sealed class TopScorerRow
{
    public long LeagueId { get; set; }
    public long PlayerId { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public int Goals { get; set; }
    public int Position { get; set; }
}
