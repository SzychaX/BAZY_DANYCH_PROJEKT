namespace Football.Relational.Infrastructure;

/// <summary>
/// Nazwy ograniczeń, które API tłumaczy na komunikaty przy konkretnych polach.
/// Pozostałe naruszenia dostają ogólny komunikat.
/// </summary>
public static class DbConstraints
{
    public const string CountryIsoCodeUnique = "ux_countries_iso_code";
    public const string LeagueCompetitionSeasonUnique = "ux_leagues_competition_season";
    public const string RoundNumberUnique = "ux_rounds_league_number";
    public const string RoundLeagueKey = "ak_rounds_league_id_id";
    public const string LeagueTeamKey = "pk_league_teams";
    public const string LineupKey = "pk_match_lineups";
    public const string EventSequenceUnique = "ux_match_events_match_sequence";
    public const string SubstitutionSequenceUnique = "ux_substitutions_match_sequence";
    public const string ContractOverlap = "ex_player_contracts_no_overlap";

    /// <summary>Unikalne ograniczenie → pole JSON i komunikat dla użytkownika.</summary>
    public static readonly IReadOnlyDictionary<string, (string Field, string Message)> UniqueFields =
        new Dictionary<string, (string, string)>
        {
            [CountryIsoCodeUnique] = ("isoCode", "Kraj o tym kodzie już istnieje."),
            [LeagueCompetitionSeasonUnique] = ("seasonId", "Te rozgrywki mają już edycję w tym sezonie."),
            [RoundNumberUnique] = ("number", "Kolejka o tym numerze już istnieje w tej edycji."),
            [LeagueTeamKey] = ("teamId", "Drużyna już uczestniczy w tej edycji."),
            [LineupKey] = ("items", "Zawodnik występuje w składzie więcej niż raz."),
            [EventSequenceUnique] = ("sequence", "Ta kolejność jest już zajęta w tym meczu."),
            [SubstitutionSequenceUnique] = ("sequence", "Ta kolejność jest już zajęta w tym meczu."),
        };
}
