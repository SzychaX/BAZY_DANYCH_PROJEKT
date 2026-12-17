using Football.Relational.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Football.Relational.Infrastructure;

/// <summary>
/// Relacyjny model rozgrywek. Reguły, które baza umie wymusić (klucze obce, unikalność,
/// CHECK, wykluczenie nakładających się kontraktów), są zapisane w schemacie.
/// API sprawdza je wcześniej, żeby zwrócić czytelny komunikat, a baza jest ostatnią linią obrony.
/// </summary>
public sealed class FootballDbContext(DbContextOptions<FootballDbContext> options) : DbContext(options)
{
    public DbSet<Country> Countries => Set<Country>();
    public DbSet<Competition> Competitions => Set<Competition>();
    public DbSet<Season> Seasons => Set<Season>();
    public DbSet<League> Leagues => Set<League>();
    public DbSet<LeagueTeam> LeagueTeams => Set<LeagueTeam>();
    public DbSet<Round> Rounds => Set<Round>();
    public DbSet<Stadium> Stadiums => Set<Stadium>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<Player> Players => Set<Player>();
    public DbSet<Coach> Coaches => Set<Coach>();
    public DbSet<Referee> Referees => Set<Referee>();
    public DbSet<PlayerContract> Contracts => Set<PlayerContract>();
    public DbSet<Transfer> Transfers => Set<Transfer>();
    public DbSet<Injury> Injuries => Set<Injury>();
    public DbSet<CoachEmployment> Employments => Set<CoachEmployment>();
    public DbSet<Match> Matches => Set<Match>();
    public DbSet<MatchReferee> MatchReferees => Set<MatchReferee>();
    public DbSet<LineupEntry> Lineups => Set<LineupEntry>();
    public DbSet<Substitution> Substitutions => Set<Substitution>();
    public DbSet<MatchEvent> Events => Set<MatchEvent>();
    public DbSet<PeriodEnd> PeriodEnds => Set<PeriodEnd>();

    public DbSet<PositionRow> Positions => Set<PositionRow>();
    public DbSet<InjuryTypeRow> InjuryTypes => Set<InjuryTypeRow>();
    public DbSet<CoachRoleRow> CoachRoles => Set<CoachRoleRow>();
    public DbSet<MatchStatusRow> MatchStatuses => Set<MatchStatusRow>();
    public DbSet<EventTypeRow> EventTypes => Set<EventTypeRow>();
    public DbSet<CurrencyRow> Currencies => Set<CurrencyRow>();

    public DbSet<MatchScoreRow> MatchScores => Set<MatchScoreRow>();
    public DbSet<StandingRow> Standings => Set<StandingRow>();
    public DbSet<TopScorerRow> TopScorers => Set<TopScorerRow>();

    private const int NameLength = 150;
    private const int CityLength = 100;
    private const int PersonNameLength = 80;
    public const int DescriptionLength = 1000;

    /// <summary>Połowa 1: 0–45, połowa 2: 46–90, doliczony czas tylko w 45. albo 90. minucie.</summary>
    private const string MatchTimeCheck =
        "added >= 0 AND (" +
        "(period = 1 AND minute BETWEEN 0 AND 45 AND (added = 0 OR minute = 45)) OR " +
        "(period = 2 AND minute BETWEEN 46 AND 90 AND (added = 0 OR minute = 90)))";

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasPostgresExtension("btree_gist");

        Dictionary<PositionRow>(b, "positions", Domain.Positions.All);
        Dictionary<InjuryTypeRow>(b, "injury_types", Domain.InjuryTypes.All);
        Dictionary<CoachRoleRow>(b, "coach_roles", Domain.CoachRoles.All);
        Dictionary<MatchStatusRow>(b, "match_statuses", Domain.MatchStatuses.All);
        Dictionary<EventTypeRow>(b, "event_types", Domain.EventTypes.All);
        Dictionary<CurrencyRow>(b, "currencies", Domain.Currencies.All);

        b.Entity<Country>(e =>
        {
            e.ToTable("countries", t =>
            {
                t.HasCheckConstraint("ck_countries_name", "btrim(name) <> ''");
                t.HasCheckConstraint("ck_countries_iso_code", "iso_code ~ '^[A-Z]{2}$'");
            });
            e.Property(x => x.Name).HasMaxLength(NameLength);
            e.Property(x => x.IsoCode).HasMaxLength(2).IsFixedLength();
            e.HasIndex(x => x.IsoCode).IsUnique().HasDatabaseName(DbConstraints.CountryIsoCodeUnique);
        });

        b.Entity<Competition>(e =>
        {
            e.ToTable("competitions", t =>
            {
                t.HasCheckConstraint("ck_competitions_name", "btrim(name) <> ''");
                t.HasCheckConstraint("ck_competitions_tier", "tier > 0");
            });
            e.Property(x => x.Name).HasMaxLength(NameLength);
            e.HasOne<Country>().WithMany().HasForeignKey(x => x.CountryId);
        });

        b.Entity<Season>(e =>
        {
            e.ToTable("seasons", t =>
            {
                t.HasCheckConstraint("ck_seasons_name", "btrim(name) <> ''");
                t.HasCheckConstraint("ck_seasons_dates", "end_date >= start_date");
            });
            e.Property(x => x.Name).HasMaxLength(50);
        });

        b.Entity<League>(e =>
        {
            e.ToTable("leagues", t => t.HasCheckConstraint("ck_leagues_name", "btrim(name) <> ''"));
            e.Property(x => x.Name).HasMaxLength(NameLength);
            e.HasOne<Competition>().WithMany().HasForeignKey(x => x.CompetitionId);
            e.HasOne<Season>().WithMany().HasForeignKey(x => x.SeasonId);
            e.HasIndex(x => new { x.CompetitionId, x.SeasonId }).IsUnique()
                .HasDatabaseName(DbConstraints.LeagueCompetitionSeasonUnique);
        });

        b.Entity<LeagueTeam>(e =>
        {
            e.ToTable("league_teams");
            e.HasKey(x => new { x.LeagueId, x.TeamId }).HasName(DbConstraints.LeagueTeamKey);
            e.HasOne<League>().WithMany().HasForeignKey(x => x.LeagueId);
            e.HasOne<Team>().WithMany().HasForeignKey(x => x.TeamId);
        });

        b.Entity<Round>(e =>
        {
            e.ToTable("rounds", t => t.HasCheckConstraint("ck_rounds_number", "number > 0"));
            e.HasOne<League>().WithMany().HasForeignKey(x => x.LeagueId);
            e.HasIndex(x => new { x.LeagueId, x.Number }).IsUnique().HasDatabaseName(DbConstraints.RoundNumberUnique);
            // Cel złożonego klucza obcego z meczów: kolejka musi należeć do edycji meczu.
            e.HasAlternateKey(x => new { x.LeagueId, x.Id }).HasName(DbConstraints.RoundLeagueKey);
        });

        b.Entity<Stadium>(e =>
        {
            e.ToTable("stadiums", t =>
            {
                t.HasCheckConstraint("ck_stadiums_name", "btrim(name) <> ''");
                t.HasCheckConstraint("ck_stadiums_capacity", "capacity IS NULL OR capacity > 0");
            });
            e.Property(x => x.Name).HasMaxLength(NameLength);
            e.Property(x => x.City).HasMaxLength(CityLength);
            e.HasOne<Country>().WithMany().HasForeignKey(x => x.CountryId);
        });

        b.Entity<Team>(e =>
        {
            e.ToTable("teams", t =>
            {
                t.HasCheckConstraint("ck_teams_name", "btrim(name) <> ''");
                // Górną granicę (bieżący rok) sprawdza API, bo CHECK nie może zależeć od daty.
                t.HasCheckConstraint("ck_teams_founded_year", "founded_year >= 1800");
            });
            e.Property(x => x.Name).HasMaxLength(NameLength);
            e.Property(x => x.City).HasMaxLength(CityLength);
            e.HasOne<Country>().WithMany().HasForeignKey(x => x.CountryId);
            e.HasOne<Stadium>().WithMany().HasForeignKey(x => x.HomeStadiumId);
        });

        Person<Player>(b, "players");
        Person<Coach>(b, "coaches");
        b.Entity<Referee>(e =>
        {
            e.ToTable("referees", t =>
            {
                t.HasCheckConstraint("ck_referees_first_name", "btrim(first_name) <> ''");
                t.HasCheckConstraint("ck_referees_last_name", "btrim(last_name) <> ''");
            });
            e.Property(x => x.FirstName).HasMaxLength(PersonNameLength);
            e.Property(x => x.LastName).HasMaxLength(PersonNameLength);
            e.HasOne<Country>().WithMany().HasForeignKey(x => x.CountryId);
        });

        b.Entity<PlayerContract>(e =>
        {
            // Brak nakładania się okresów wymusza ograniczenie EXCLUDE dodane w migracji DatabaseObjects.
            e.ToTable("player_contracts", t =>
            {
                t.HasCheckConstraint("ck_player_contracts_dates", "end_date IS NULL OR end_date >= start_date");
                t.HasCheckConstraint("ck_player_contracts_shirt_number", "shirt_number IS NULL OR shirt_number BETWEEN 1 AND 99");
                t.HasCheckConstraint("ck_player_contracts_salary", "salary IS NULL OR salary >= 0");
                t.HasCheckConstraint("ck_player_contracts_salary_currency", "(salary IS NULL) = (currency_code IS NULL)");
            });
            e.Property(x => x.Salary).HasPrecision(12, 2);
            e.HasOne<Player>().WithMany().HasForeignKey(x => x.PlayerId);
            e.HasOne<Team>().WithMany().HasForeignKey(x => x.TeamId);
            e.HasOne<PositionRow>().WithMany().HasForeignKey(x => x.PositionCode);
            e.HasOne<CurrencyRow>().WithMany().HasForeignKey(x => x.CurrencyCode);
        });

        b.Entity<Transfer>(e =>
        {
            e.ToTable("player_transfers", t =>
            {
                t.HasCheckConstraint("ck_player_transfers_teams", "from_team_id <> to_team_id");
                t.HasCheckConstraint("ck_player_transfers_amount", "amount IS NULL OR amount >= 0");
                t.HasCheckConstraint("ck_player_transfers_amount_currency", "(amount IS NULL) = (currency_code IS NULL)");
            });
            e.Property(x => x.Amount).HasPrecision(12, 2);
            e.HasOne<Player>().WithMany().HasForeignKey(x => x.PlayerId);
            e.HasOne<Team>().WithMany().HasForeignKey(x => x.FromTeamId);
            e.HasOne<Team>().WithMany().HasForeignKey(x => x.ToTeamId);
            e.HasOne<CurrencyRow>().WithMany().HasForeignKey(x => x.CurrencyCode);
        });

        b.Entity<Injury>(e =>
        {
            e.ToTable("player_injuries", t =>
                t.HasCheckConstraint("ck_player_injuries_dates", "end_date IS NULL OR end_date >= start_date"));
            e.Property(x => x.Description).HasMaxLength(DescriptionLength);
            e.HasOne<Player>().WithMany().HasForeignKey(x => x.PlayerId);
            e.HasOne<InjuryTypeRow>().WithMany().HasForeignKey(x => x.InjuryTypeCode);
        });

        b.Entity<CoachEmployment>(e =>
        {
            e.ToTable("coach_employments", t =>
                t.HasCheckConstraint("ck_coach_employments_dates", "end_date IS NULL OR end_date >= start_date"));
            e.HasOne<Coach>().WithMany().HasForeignKey(x => x.CoachId);
            e.HasOne<Team>().WithMany().HasForeignKey(x => x.TeamId);
            e.HasOne<CoachRoleRow>().WithMany().HasForeignKey(x => x.RoleCode);
        });

        b.Entity<Match>(e =>
        {
            e.ToTable("matches", t => t.HasCheckConstraint("ck_matches_teams", "host_team_id <> guest_team_id"));
            e.HasOne<League>().WithMany().HasForeignKey(x => x.LeagueId);
            // Złożone klucze obce: kolejka i obie drużyny muszą należeć do edycji ligi meczu.
            e.HasOne<Round>().WithMany().HasForeignKey(x => new { x.LeagueId, x.RoundId })
                .HasPrincipalKey(r => new { r.LeagueId, r.Id });
            e.HasOne<LeagueTeam>().WithMany().HasForeignKey(x => new { x.LeagueId, x.HostTeamId });
            e.HasOne<LeagueTeam>().WithMany().HasForeignKey(x => new { x.LeagueId, x.GuestTeamId });
            e.HasOne<Stadium>().WithMany().HasForeignKey(x => x.StadiumId);
            e.HasOne<MatchStatusRow>().WithMany().HasForeignKey(x => x.StatusCode);
            e.HasMany(x => x.Referees).WithOne().HasForeignKey(x => x.MatchId);
            e.HasIndex(x => x.GameDate);
        });

        b.Entity<MatchReferee>(e =>
        {
            e.ToTable("match_referees");
            e.HasKey(x => new { x.MatchId, x.RefereeId });
            e.HasOne<Referee>().WithMany().HasForeignKey(x => x.RefereeId);
        });

        b.Entity<LineupEntry>(e =>
        {
            e.ToTable("match_lineups");
            e.HasKey(x => new { x.MatchId, x.PlayerId }).HasName(DbConstraints.LineupKey);
            e.HasOne<Match>().WithMany().HasForeignKey(x => x.MatchId);
            e.HasOne<Team>().WithMany().HasForeignKey(x => x.TeamId);
            e.HasOne<Player>().WithMany().HasForeignKey(x => x.PlayerId);
        });

        b.Entity<Substitution>(e =>
        {
            e.ToTable("match_substitutions", t =>
            {
                t.HasCheckConstraint("ck_match_substitutions_time", MatchTimeCheck);
                t.HasCheckConstraint("ck_match_substitutions_players", "player_out_id <> player_in_id");
                t.HasCheckConstraint("ck_match_substitutions_sequence", "sequence > 0");
            });
            e.HasOne<Match>().WithMany().HasForeignKey(x => x.MatchId);
            e.HasOne<Team>().WithMany().HasForeignKey(x => x.TeamId);
            e.HasOne<Player>().WithMany().HasForeignKey(x => x.PlayerOutId);
            e.HasOne<Player>().WithMany().HasForeignKey(x => x.PlayerInId);
            e.HasIndex(x => new { x.MatchId, x.Sequence }).IsUnique()
                .HasDatabaseName(DbConstraints.SubstitutionSequenceUnique);
        });

        b.Entity<MatchEvent>(e =>
        {
            e.ToTable("match_events", t =>
            {
                t.HasCheckConstraint("ck_match_events_time", MatchTimeCheck);
                t.HasCheckConstraint("ck_match_events_assist", "assist_player_id IS NULL OR assist_player_id <> player_id");
                t.HasCheckConstraint("ck_match_events_sequence", "sequence > 0");
            });
            e.Property(x => x.Description).HasMaxLength(DescriptionLength);
            e.HasOne<Match>().WithMany().HasForeignKey(x => x.MatchId);
            e.HasOne<EventTypeRow>().WithMany().HasForeignKey(x => x.TypeCode);
            e.HasOne<Team>().WithMany().HasForeignKey(x => x.TeamId);
            e.HasOne<Player>().WithMany().HasForeignKey(x => x.PlayerId);
            e.HasOne<Player>().WithMany().HasForeignKey(x => x.AssistPlayerId);
            e.HasIndex(x => new { x.MatchId, x.Sequence }).IsUnique()
                .HasDatabaseName(DbConstraints.EventSequenceUnique);
        });

        b.Entity<PeriodEnd>(e =>
        {
            e.ToTable("match_period_ends", t => t.HasCheckConstraint("ck_match_period_ends_time",
                "added >= 0 AND ((period = 1 AND minute = 45) OR (period = 2 AND minute = 90))"));
            e.HasKey(x => new { x.MatchId, x.Period });
            e.HasOne<Match>().WithMany().HasForeignKey(x => x.MatchId);
        });

        b.Entity<MatchScoreRow>().HasNoKey().ToView("v_match_scores");
        b.Entity<StandingRow>().HasNoKey().ToView("v_league_standings");
        b.Entity<TopScorerRow>().HasNoKey().ToView("v_top_scorers");

        // Kontrakt: rekordu powiązanego z innymi danymi nie da się usunąć (409).
        // Wyjątkiem są sędziowie meczu i końce połów, które są częścią samego meczu.
        foreach (var foreignKey in b.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
        {
            var ownedByMatch = foreignKey.PrincipalEntityType.ClrType == typeof(Match)
                && foreignKey.DeclaringEntityType.ClrType is var dependent
                && (dependent == typeof(MatchReferee) || dependent == typeof(PeriodEnd));
            foreignKey.DeleteBehavior = ownedByMatch ? DeleteBehavior.Cascade : DeleteBehavior.Restrict;
        }
    }

    private static void Person<T>(ModelBuilder b, string table) where T : class
    {
        b.Entity<T>(e =>
        {
            e.ToTable(table, t =>
            {
                t.HasCheckConstraint($"ck_{table}_first_name", "btrim(first_name) <> ''");
                t.HasCheckConstraint($"ck_{table}_last_name", "btrim(last_name) <> ''");
            });
            e.Property<string>("FirstName").HasMaxLength(PersonNameLength);
            e.Property<string>("LastName").HasMaxLength(PersonNameLength);
            e.HasOne<Country>().WithMany().HasForeignKey("CountryId");
        });
    }

    private static void Dictionary<T>(ModelBuilder b, string table, IReadOnlyDictionary<string, string> values)
        where T : DictionaryRow, new()
    {
        b.Entity<T>(e =>
        {
            e.ToTable(table);
            e.HasKey(x => x.Code);
            e.Property(x => x.Code).HasMaxLength(30);
            e.Property(x => x.NamePl).HasMaxLength(100);
            e.HasData(values.Select(v => new T { Code = v.Key, NamePl = v.Value }));
        });
    }
}
