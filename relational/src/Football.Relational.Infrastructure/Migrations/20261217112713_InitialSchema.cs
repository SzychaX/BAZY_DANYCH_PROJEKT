using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Football.Relational.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:btree_gist", ",,");

            migrationBuilder.CreateTable(
                name: "coach_roles",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    name_pl = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_coach_roles", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "countries",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    iso_code = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_countries", x => x.id);
                    table.CheckConstraint("ck_countries_iso_code", "iso_code ~ '^[A-Z]{2}$'");
                    table.CheckConstraint("ck_countries_name", "btrim(name) <> ''");
                });

            migrationBuilder.CreateTable(
                name: "currencies",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    name_pl = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_currencies", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "event_types",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    name_pl = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_event_types", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "injury_types",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    name_pl = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_injury_types", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "match_statuses",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    name_pl = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_match_statuses", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "positions",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    name_pl = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_positions", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "seasons",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_seasons", x => x.id);
                    table.CheckConstraint("ck_seasons_dates", "end_date >= start_date");
                    table.CheckConstraint("ck_seasons_name", "btrim(name) <> ''");
                });

            migrationBuilder.CreateTable(
                name: "coaches",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    first_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    last_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    birth_date = table.Column<DateOnly>(type: "date", nullable: false),
                    country_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_coaches", x => x.id);
                    table.CheckConstraint("ck_coaches_first_name", "btrim(first_name) <> ''");
                    table.CheckConstraint("ck_coaches_last_name", "btrim(last_name) <> ''");
                    table.ForeignKey(
                        name: "fk_coaches_countries_country_id",
                        column: x => x.country_id,
                        principalTable: "countries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "competitions",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    country_id = table.Column<long>(type: "bigint", nullable: false),
                    tier = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_competitions", x => x.id);
                    table.CheckConstraint("ck_competitions_name", "btrim(name) <> ''");
                    table.CheckConstraint("ck_competitions_tier", "tier > 0");
                    table.ForeignKey(
                        name: "fk_competitions_countries_country_id",
                        column: x => x.country_id,
                        principalTable: "countries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "players",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    first_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    last_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    birth_date = table.Column<DateOnly>(type: "date", nullable: false),
                    country_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_players", x => x.id);
                    table.CheckConstraint("ck_players_first_name", "btrim(first_name) <> ''");
                    table.CheckConstraint("ck_players_last_name", "btrim(last_name) <> ''");
                    table.ForeignKey(
                        name: "fk_players_countries_country_id",
                        column: x => x.country_id,
                        principalTable: "countries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "referees",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    first_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    last_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    country_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_referees", x => x.id);
                    table.CheckConstraint("ck_referees_first_name", "btrim(first_name) <> ''");
                    table.CheckConstraint("ck_referees_last_name", "btrim(last_name) <> ''");
                    table.ForeignKey(
                        name: "fk_referees_countries_country_id",
                        column: x => x.country_id,
                        principalTable: "countries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stadiums",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    capacity = table.Column<int>(type: "integer", nullable: true),
                    country_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stadiums", x => x.id);
                    table.CheckConstraint("ck_stadiums_capacity", "capacity IS NULL OR capacity > 0");
                    table.CheckConstraint("ck_stadiums_name", "btrim(name) <> ''");
                    table.ForeignKey(
                        name: "fk_stadiums_countries_country_id",
                        column: x => x.country_id,
                        principalTable: "countries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "leagues",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    competition_id = table.Column<long>(type: "bigint", nullable: false),
                    season_id = table.Column<long>(type: "bigint", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leagues", x => x.id);
                    table.CheckConstraint("ck_leagues_name", "btrim(name) <> ''");
                    table.ForeignKey(
                        name: "fk_leagues_competitions_competition_id",
                        column: x => x.competition_id,
                        principalTable: "competitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_leagues_seasons_season_id",
                        column: x => x.season_id,
                        principalTable: "seasons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "player_injuries",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    player_id = table.Column<long>(type: "bigint", nullable: false),
                    injury_type_code = table.Column<string>(type: "character varying(30)", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_player_injuries", x => x.id);
                    table.CheckConstraint("ck_player_injuries_dates", "end_date IS NULL OR end_date >= start_date");
                    table.ForeignKey(
                        name: "fk_player_injuries_injury_types_injury_type_code",
                        column: x => x.injury_type_code,
                        principalTable: "injury_types",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_player_injuries_players_player_id",
                        column: x => x.player_id,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "teams",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    founded_year = table.Column<int>(type: "integer", nullable: false),
                    country_id = table.Column<long>(type: "bigint", nullable: false),
                    home_stadium_id = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_teams", x => x.id);
                    table.CheckConstraint("ck_teams_founded_year", "founded_year >= 1800");
                    table.CheckConstraint("ck_teams_name", "btrim(name) <> ''");
                    table.ForeignKey(
                        name: "fk_teams_countries_country_id",
                        column: x => x.country_id,
                        principalTable: "countries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_teams_stadiums_home_stadium_id",
                        column: x => x.home_stadium_id,
                        principalTable: "stadiums",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "rounds",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    league_id = table.Column<long>(type: "bigint", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rounds", x => x.id);
                    table.UniqueConstraint("ak_rounds_league_id_id", x => new { x.league_id, x.id });
                    table.CheckConstraint("ck_rounds_number", "number > 0");
                    table.ForeignKey(
                        name: "fk_rounds_leagues_league_id",
                        column: x => x.league_id,
                        principalTable: "leagues",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "coach_employments",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    coach_id = table.Column<long>(type: "bigint", nullable: false),
                    team_id = table.Column<long>(type: "bigint", nullable: false),
                    role_code = table.Column<string>(type: "character varying(30)", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_coach_employments", x => x.id);
                    table.CheckConstraint("ck_coach_employments_dates", "end_date IS NULL OR end_date >= start_date");
                    table.ForeignKey(
                        name: "fk_coach_employments_coach_roles_role_code",
                        column: x => x.role_code,
                        principalTable: "coach_roles",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_coach_employments_coaches_coach_id",
                        column: x => x.coach_id,
                        principalTable: "coaches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_coach_employments_teams_team_id",
                        column: x => x.team_id,
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "league_teams",
                columns: table => new
                {
                    league_id = table.Column<long>(type: "bigint", nullable: false),
                    team_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_league_teams", x => new { x.league_id, x.team_id });
                    table.ForeignKey(
                        name: "fk_league_teams_leagues_league_id",
                        column: x => x.league_id,
                        principalTable: "leagues",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_league_teams_teams_team_id",
                        column: x => x.team_id,
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "player_contracts",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    player_id = table.Column<long>(type: "bigint", nullable: false),
                    team_id = table.Column<long>(type: "bigint", nullable: false),
                    position_code = table.Column<string>(type: "character varying(30)", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    shirt_number = table.Column<int>(type: "integer", nullable: true),
                    salary = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    currency_code = table.Column<string>(type: "character varying(30)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_player_contracts", x => x.id);
                    table.CheckConstraint("ck_player_contracts_dates", "end_date IS NULL OR end_date >= start_date");
                    table.CheckConstraint("ck_player_contracts_salary", "salary IS NULL OR salary >= 0");
                    table.CheckConstraint("ck_player_contracts_salary_currency", "(salary IS NULL) = (currency_code IS NULL)");
                    table.CheckConstraint("ck_player_contracts_shirt_number", "shirt_number IS NULL OR shirt_number BETWEEN 1 AND 99");
                    table.ForeignKey(
                        name: "fk_player_contracts_currencies_currency_code",
                        column: x => x.currency_code,
                        principalTable: "currencies",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_player_contracts_players_player_id",
                        column: x => x.player_id,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_player_contracts_positions_position_code",
                        column: x => x.position_code,
                        principalTable: "positions",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_player_contracts_teams_team_id",
                        column: x => x.team_id,
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "player_transfers",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    player_id = table.Column<long>(type: "bigint", nullable: false),
                    from_team_id = table.Column<long>(type: "bigint", nullable: false),
                    to_team_id = table.Column<long>(type: "bigint", nullable: false),
                    transfer_date = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    currency_code = table.Column<string>(type: "character varying(30)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_player_transfers", x => x.id);
                    table.CheckConstraint("ck_player_transfers_amount", "amount IS NULL OR amount >= 0");
                    table.CheckConstraint("ck_player_transfers_amount_currency", "(amount IS NULL) = (currency_code IS NULL)");
                    table.CheckConstraint("ck_player_transfers_teams", "from_team_id <> to_team_id");
                    table.ForeignKey(
                        name: "fk_player_transfers_currencies_currency_code",
                        column: x => x.currency_code,
                        principalTable: "currencies",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_player_transfers_players_player_id",
                        column: x => x.player_id,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_player_transfers_teams_from_team_id",
                        column: x => x.from_team_id,
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_player_transfers_teams_to_team_id",
                        column: x => x.to_team_id,
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "matches",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    league_id = table.Column<long>(type: "bigint", nullable: false),
                    round_id = table.Column<long>(type: "bigint", nullable: false),
                    stadium_id = table.Column<long>(type: "bigint", nullable: false),
                    host_team_id = table.Column<long>(type: "bigint", nullable: false),
                    guest_team_id = table.Column<long>(type: "bigint", nullable: false),
                    game_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    status_code = table.Column<string>(type: "character varying(30)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_matches", x => x.id);
                    table.CheckConstraint("ck_matches_teams", "host_team_id <> guest_team_id");
                    table.ForeignKey(
                        name: "fk_matches_league_teams_league_id_guest_team_id",
                        columns: x => new { x.league_id, x.guest_team_id },
                        principalTable: "league_teams",
                        principalColumns: new[] { "league_id", "team_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_matches_league_teams_league_id_host_team_id",
                        columns: x => new { x.league_id, x.host_team_id },
                        principalTable: "league_teams",
                        principalColumns: new[] { "league_id", "team_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_matches_leagues_league_id",
                        column: x => x.league_id,
                        principalTable: "leagues",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_matches_match_statuses_status_code",
                        column: x => x.status_code,
                        principalTable: "match_statuses",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_matches_rounds_league_id_round_id",
                        columns: x => new { x.league_id, x.round_id },
                        principalTable: "rounds",
                        principalColumns: new[] { "league_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_matches_stadiums_stadium_id",
                        column: x => x.stadium_id,
                        principalTable: "stadiums",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "match_events",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    match_id = table.Column<long>(type: "bigint", nullable: false),
                    type_code = table.Column<string>(type: "character varying(30)", nullable: false),
                    team_id = table.Column<long>(type: "bigint", nullable: false),
                    player_id = table.Column<long>(type: "bigint", nullable: false),
                    assist_player_id = table.Column<long>(type: "bigint", nullable: true),
                    period = table.Column<int>(type: "integer", nullable: false),
                    minute = table.Column<int>(type: "integer", nullable: false),
                    added = table.Column<int>(type: "integer", nullable: false),
                    sequence = table.Column<int>(type: "integer", nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_match_events", x => x.id);
                    table.CheckConstraint("ck_match_events_assist", "assist_player_id IS NULL OR assist_player_id <> player_id");
                    table.CheckConstraint("ck_match_events_sequence", "sequence > 0");
                    table.CheckConstraint("ck_match_events_time", "added >= 0 AND ((period = 1 AND minute BETWEEN 0 AND 45 AND (added = 0 OR minute = 45)) OR (period = 2 AND minute BETWEEN 46 AND 90 AND (added = 0 OR minute = 90)))");
                    table.ForeignKey(
                        name: "fk_match_events_event_types_type_code",
                        column: x => x.type_code,
                        principalTable: "event_types",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_match_events_matches_match_id",
                        column: x => x.match_id,
                        principalTable: "matches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_match_events_players_assist_player_id",
                        column: x => x.assist_player_id,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_match_events_players_player_id",
                        column: x => x.player_id,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_match_events_teams_team_id",
                        column: x => x.team_id,
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "match_lineups",
                columns: table => new
                {
                    match_id = table.Column<long>(type: "bigint", nullable: false),
                    player_id = table.Column<long>(type: "bigint", nullable: false),
                    team_id = table.Column<long>(type: "bigint", nullable: false),
                    is_starting = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_match_lineups", x => new { x.match_id, x.player_id });
                    table.ForeignKey(
                        name: "fk_match_lineups_matches_match_id",
                        column: x => x.match_id,
                        principalTable: "matches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_match_lineups_players_player_id",
                        column: x => x.player_id,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_match_lineups_teams_team_id",
                        column: x => x.team_id,
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "match_period_ends",
                columns: table => new
                {
                    match_id = table.Column<long>(type: "bigint", nullable: false),
                    period = table.Column<int>(type: "integer", nullable: false),
                    minute = table.Column<int>(type: "integer", nullable: false),
                    added = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_match_period_ends", x => new { x.match_id, x.period });
                    table.CheckConstraint("ck_match_period_ends_time", "added >= 0 AND ((period = 1 AND minute = 45) OR (period = 2 AND minute = 90))");
                    table.ForeignKey(
                        name: "fk_match_period_ends_matches_match_id",
                        column: x => x.match_id,
                        principalTable: "matches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "match_referees",
                columns: table => new
                {
                    match_id = table.Column<long>(type: "bigint", nullable: false),
                    referee_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_match_referees", x => new { x.match_id, x.referee_id });
                    table.ForeignKey(
                        name: "fk_match_referees_matches_match_id",
                        column: x => x.match_id,
                        principalTable: "matches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_match_referees_referees_referee_id",
                        column: x => x.referee_id,
                        principalTable: "referees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "match_substitutions",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    match_id = table.Column<long>(type: "bigint", nullable: false),
                    team_id = table.Column<long>(type: "bigint", nullable: false),
                    player_out_id = table.Column<long>(type: "bigint", nullable: false),
                    player_in_id = table.Column<long>(type: "bigint", nullable: false),
                    period = table.Column<int>(type: "integer", nullable: false),
                    minute = table.Column<int>(type: "integer", nullable: false),
                    added = table.Column<int>(type: "integer", nullable: false),
                    sequence = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_match_substitutions", x => x.id);
                    table.CheckConstraint("ck_match_substitutions_players", "player_out_id <> player_in_id");
                    table.CheckConstraint("ck_match_substitutions_sequence", "sequence > 0");
                    table.CheckConstraint("ck_match_substitutions_time", "added >= 0 AND ((period = 1 AND minute BETWEEN 0 AND 45 AND (added = 0 OR minute = 45)) OR (period = 2 AND minute BETWEEN 46 AND 90 AND (added = 0 OR minute = 90)))");
                    table.ForeignKey(
                        name: "fk_match_substitutions_matches_match_id",
                        column: x => x.match_id,
                        principalTable: "matches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_match_substitutions_players_player_in_id",
                        column: x => x.player_in_id,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_match_substitutions_players_player_out_id",
                        column: x => x.player_out_id,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_match_substitutions_teams_team_id",
                        column: x => x.team_id,
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "coach_roles",
                columns: new[] { "code", "name_pl" },
                values: new object[,]
                {
                    { "assistant_coach", "Asystent" },
                    { "head_coach", "Pierwszy trener" },
                    { "other", "Inna" }
                });

            migrationBuilder.InsertData(
                table: "currencies",
                columns: new[] { "code", "name_pl" },
                values: new object[,]
                {
                    { "EUR", "Euro" },
                    { "PLN", "Złoty polski" }
                });

            migrationBuilder.InsertData(
                table: "event_types",
                columns: new[] { "code", "name_pl" },
                values: new object[,]
                {
                    { "goal", "Bramka" },
                    { "own_goal", "Bramka samobójcza" },
                    { "penalty_goal", "Bramka z karnego" },
                    { "red_card", "Czerwona kartka" },
                    { "yellow_card", "Żółta kartka" }
                });

            migrationBuilder.InsertData(
                table: "injury_types",
                columns: new[] { "code", "name_pl" },
                values: new object[,]
                {
                    { "fracture", "Złamanie" },
                    { "other", "Inna" },
                    { "sprain", "Skręcenie" },
                    { "strain", "Naciągnięcie" }
                });

            migrationBuilder.InsertData(
                table: "match_statuses",
                columns: new[] { "code", "name_pl" },
                values: new object[,]
                {
                    { "cancelled", "Odwołany" },
                    { "finished", "Zakończony" },
                    { "in_progress", "W trakcie" },
                    { "scheduled", "Zaplanowany" }
                });

            migrationBuilder.InsertData(
                table: "positions",
                columns: new[] { "code", "name_pl" },
                values: new object[,]
                {
                    { "defender", "Obrońca" },
                    { "forward", "Napastnik" },
                    { "goalkeeper", "Bramkarz" },
                    { "midfielder", "Pomocnik" },
                    { "other", "Inna" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_coach_employments_coach_id",
                table: "coach_employments",
                column: "coach_id");

            migrationBuilder.CreateIndex(
                name: "ix_coach_employments_role_code",
                table: "coach_employments",
                column: "role_code");

            migrationBuilder.CreateIndex(
                name: "ix_coach_employments_team_id",
                table: "coach_employments",
                column: "team_id");

            migrationBuilder.CreateIndex(
                name: "ix_coaches_country_id",
                table: "coaches",
                column: "country_id");

            migrationBuilder.CreateIndex(
                name: "ix_competitions_country_id",
                table: "competitions",
                column: "country_id");

            migrationBuilder.CreateIndex(
                name: "ux_countries_iso_code",
                table: "countries",
                column: "iso_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_league_teams_team_id",
                table: "league_teams",
                column: "team_id");

            migrationBuilder.CreateIndex(
                name: "ix_leagues_season_id",
                table: "leagues",
                column: "season_id");

            migrationBuilder.CreateIndex(
                name: "ux_leagues_competition_season",
                table: "leagues",
                columns: new[] { "competition_id", "season_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_match_events_assist_player_id",
                table: "match_events",
                column: "assist_player_id");

            migrationBuilder.CreateIndex(
                name: "ix_match_events_player_id",
                table: "match_events",
                column: "player_id");

            migrationBuilder.CreateIndex(
                name: "ix_match_events_team_id",
                table: "match_events",
                column: "team_id");

            migrationBuilder.CreateIndex(
                name: "ix_match_events_type_code",
                table: "match_events",
                column: "type_code");

            migrationBuilder.CreateIndex(
                name: "ux_match_events_match_sequence",
                table: "match_events",
                columns: new[] { "match_id", "sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_match_lineups_player_id",
                table: "match_lineups",
                column: "player_id");

            migrationBuilder.CreateIndex(
                name: "ix_match_lineups_team_id",
                table: "match_lineups",
                column: "team_id");

            migrationBuilder.CreateIndex(
                name: "ix_match_referees_referee_id",
                table: "match_referees",
                column: "referee_id");

            migrationBuilder.CreateIndex(
                name: "ix_match_substitutions_player_in_id",
                table: "match_substitutions",
                column: "player_in_id");

            migrationBuilder.CreateIndex(
                name: "ix_match_substitutions_player_out_id",
                table: "match_substitutions",
                column: "player_out_id");

            migrationBuilder.CreateIndex(
                name: "ix_match_substitutions_team_id",
                table: "match_substitutions",
                column: "team_id");

            migrationBuilder.CreateIndex(
                name: "ux_substitutions_match_sequence",
                table: "match_substitutions",
                columns: new[] { "match_id", "sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_matches_game_date",
                table: "matches",
                column: "game_date");

            migrationBuilder.CreateIndex(
                name: "ix_matches_league_id_guest_team_id",
                table: "matches",
                columns: new[] { "league_id", "guest_team_id" });

            migrationBuilder.CreateIndex(
                name: "ix_matches_league_id_host_team_id",
                table: "matches",
                columns: new[] { "league_id", "host_team_id" });

            migrationBuilder.CreateIndex(
                name: "ix_matches_league_id_round_id",
                table: "matches",
                columns: new[] { "league_id", "round_id" });

            migrationBuilder.CreateIndex(
                name: "ix_matches_stadium_id",
                table: "matches",
                column: "stadium_id");

            migrationBuilder.CreateIndex(
                name: "ix_matches_status_code",
                table: "matches",
                column: "status_code");

            migrationBuilder.CreateIndex(
                name: "ix_player_contracts_currency_code",
                table: "player_contracts",
                column: "currency_code");

            migrationBuilder.CreateIndex(
                name: "ix_player_contracts_player_id",
                table: "player_contracts",
                column: "player_id");

            migrationBuilder.CreateIndex(
                name: "ix_player_contracts_position_code",
                table: "player_contracts",
                column: "position_code");

            migrationBuilder.CreateIndex(
                name: "ix_player_contracts_team_id",
                table: "player_contracts",
                column: "team_id");

            migrationBuilder.CreateIndex(
                name: "ix_player_injuries_injury_type_code",
                table: "player_injuries",
                column: "injury_type_code");

            migrationBuilder.CreateIndex(
                name: "ix_player_injuries_player_id",
                table: "player_injuries",
                column: "player_id");

            migrationBuilder.CreateIndex(
                name: "ix_player_transfers_currency_code",
                table: "player_transfers",
                column: "currency_code");

            migrationBuilder.CreateIndex(
                name: "ix_player_transfers_from_team_id",
                table: "player_transfers",
                column: "from_team_id");

            migrationBuilder.CreateIndex(
                name: "ix_player_transfers_player_id",
                table: "player_transfers",
                column: "player_id");

            migrationBuilder.CreateIndex(
                name: "ix_player_transfers_to_team_id",
                table: "player_transfers",
                column: "to_team_id");

            migrationBuilder.CreateIndex(
                name: "ix_players_country_id",
                table: "players",
                column: "country_id");

            migrationBuilder.CreateIndex(
                name: "ix_referees_country_id",
                table: "referees",
                column: "country_id");

            migrationBuilder.CreateIndex(
                name: "ux_rounds_league_number",
                table: "rounds",
                columns: new[] { "league_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stadiums_country_id",
                table: "stadiums",
                column: "country_id");

            migrationBuilder.CreateIndex(
                name: "ix_teams_country_id",
                table: "teams",
                column: "country_id");

            migrationBuilder.CreateIndex(
                name: "ix_teams_home_stadium_id",
                table: "teams",
                column: "home_stadium_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "coach_employments");

            migrationBuilder.DropTable(
                name: "match_events");

            migrationBuilder.DropTable(
                name: "match_lineups");

            migrationBuilder.DropTable(
                name: "match_period_ends");

            migrationBuilder.DropTable(
                name: "match_referees");

            migrationBuilder.DropTable(
                name: "match_substitutions");

            migrationBuilder.DropTable(
                name: "player_contracts");

            migrationBuilder.DropTable(
                name: "player_injuries");

            migrationBuilder.DropTable(
                name: "player_transfers");

            migrationBuilder.DropTable(
                name: "coach_roles");

            migrationBuilder.DropTable(
                name: "coaches");

            migrationBuilder.DropTable(
                name: "event_types");

            migrationBuilder.DropTable(
                name: "referees");

            migrationBuilder.DropTable(
                name: "matches");

            migrationBuilder.DropTable(
                name: "positions");

            migrationBuilder.DropTable(
                name: "injury_types");

            migrationBuilder.DropTable(
                name: "currencies");

            migrationBuilder.DropTable(
                name: "players");

            migrationBuilder.DropTable(
                name: "league_teams");

            migrationBuilder.DropTable(
                name: "match_statuses");

            migrationBuilder.DropTable(
                name: "rounds");

            migrationBuilder.DropTable(
                name: "teams");

            migrationBuilder.DropTable(
                name: "leagues");

            migrationBuilder.DropTable(
                name: "stadiums");

            migrationBuilder.DropTable(
                name: "competitions");

            migrationBuilder.DropTable(
                name: "seasons");

            migrationBuilder.DropTable(
                name: "countries");
        }
    }
}
