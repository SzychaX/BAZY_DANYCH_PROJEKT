namespace Football.Relational.Domain;

/// <summary>Rekord z kluczem zastępczym. Identyfikator jest w API łańcuchem.</summary>
public interface IEntity
{
    long Id { get; }
}

public sealed class Country : IEntity
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string IsoCode { get; set; } = "";
}

public sealed class Competition : IEntity
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public long CountryId { get; set; }
    public int Tier { get; set; }
}

public sealed class Season : IEntity
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}

/// <summary>Edycja rozgrywek w konkretnym sezonie.</summary>
public sealed class League : IEntity
{
    public long Id { get; set; }
    public long CompetitionId { get; set; }
    public long SeasonId { get; set; }
    public string Name { get; set; } = "";
}

public sealed class LeagueTeam
{
    public long LeagueId { get; set; }
    public long TeamId { get; set; }
}

public sealed class Round : IEntity
{
    public long Id { get; set; }
    public long LeagueId { get; set; }
    public int Number { get; set; }
}

public sealed class Stadium : IEntity
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string City { get; set; } = "";
    public int? Capacity { get; set; }
    public long CountryId { get; set; }
}

public sealed class Team : IEntity
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string City { get; set; } = "";
    public int FoundedYear { get; set; }
    public long CountryId { get; set; }
    public long? HomeStadiumId { get; set; }
}

public sealed class Player : IEntity
{
    public long Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public DateOnly BirthDate { get; set; }
    public long CountryId { get; set; }
}

public sealed class Coach : IEntity
{
    public long Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public DateOnly BirthDate { get; set; }
    public long CountryId { get; set; }
}

public sealed class Referee : IEntity
{
    public long Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public long CountryId { get; set; }
}

public sealed class PlayerContract : IEntity
{
    public long Id { get; set; }
    public long PlayerId { get; set; }
    public long TeamId { get; set; }
    public string PositionCode { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public int? ShirtNumber { get; set; }
    public decimal? Salary { get; set; }
    public string? CurrencyCode { get; set; }
}

public sealed class Transfer : IEntity
{
    public long Id { get; set; }
    public long PlayerId { get; set; }
    public long FromTeamId { get; set; }
    public long ToTeamId { get; set; }
    public DateOnly TransferDate { get; set; }
    public decimal? Amount { get; set; }
    public string? CurrencyCode { get; set; }
}

public sealed class Injury : IEntity
{
    public long Id { get; set; }
    public long PlayerId { get; set; }
    public string InjuryTypeCode { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string Description { get; set; } = "";
}

public sealed class CoachEmployment : IEntity
{
    public long Id { get; set; }
    public long CoachId { get; set; }
    public long TeamId { get; set; }
    public string RoleCode { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}

public sealed class Match : IEntity
{
    public long Id { get; set; }
    public long LeagueId { get; set; }
    public long RoundId { get; set; }
    public long StadiumId { get; set; }
    public long HostTeamId { get; set; }
    public long GuestTeamId { get; set; }
    /// <summary>Czas UTC.</summary>
    public DateTime GameDate { get; set; }
    public string StatusCode { get; set; } = MatchStatuses.Scheduled;
    public List<MatchReferee> Referees { get; set; } = [];
}

public sealed class MatchReferee
{
    public long MatchId { get; set; }
    public long RefereeId { get; set; }
}

public sealed class LineupEntry
{
    public long MatchId { get; set; }
    public long TeamId { get; set; }
    public long PlayerId { get; set; }
    public bool IsStarting { get; set; }
}

public sealed class Substitution : IEntity
{
    public long Id { get; set; }
    public long MatchId { get; set; }
    public long TeamId { get; set; }
    public long PlayerOutId { get; set; }
    public long PlayerInId { get; set; }
    public int Period { get; set; }
    public int Minute { get; set; }
    public int Added { get; set; }
    public int Sequence { get; set; }
}

public sealed class MatchEvent : IEntity
{
    public long Id { get; set; }
    public long MatchId { get; set; }
    public string TypeCode { get; set; } = "";
    public long TeamId { get; set; }
    public long PlayerId { get; set; }
    public long? AssistPlayerId { get; set; }
    public int Period { get; set; }
    public int Minute { get; set; }
    public int Added { get; set; }
    public int Sequence { get; set; }
    public string Description { get; set; } = "";
}

public sealed class PeriodEnd
{
    public long MatchId { get; set; }
    public int Period { get; set; }
    public int Minute { get; set; }
    public int Added { get; set; }
}
