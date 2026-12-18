using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Football.Relational.Infrastructure.Migrations
{
    /// <summary>
    /// Obiekty bazy, których EF Core nie opisuje modelem: ograniczenie EXCLUDE
    /// dla nakładających się kontraktów oraz widoki raportowe.
    /// </summary>
    public partial class DatabaseObjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Dwa kontrakty tego samego zawodnika nie mogą obejmować wspólnego dnia.
            // Przedział '[]' jest domknięty z obu stron, a NULL w end_date oznacza brak końca.
            migrationBuilder.Sql("""
                ALTER TABLE player_contracts
                    ADD CONSTRAINT ex_player_contracts_no_overlap
                    EXCLUDE USING gist (player_id WITH =, daterange(start_date, end_date, '[]') WITH &&);
                """);

            // Wynik nie jest przechowywany: wynika wyłącznie z zapisanych bramek.
            // Bramka samobójcza (team_id = drużyna zawodnika) liczy się przeciwnikowi.
            migrationBuilder.Sql("""
                CREATE VIEW v_match_scores AS
                SELECT m.id AS match_id,
                       COUNT(e.id) FILTER (WHERE (e.type_code IN ('goal', 'penalty_goal') AND e.team_id = m.host_team_id)
                                            OR (e.type_code = 'own_goal' AND e.team_id = m.guest_team_id))::int AS host_score,
                       COUNT(e.id) FILTER (WHERE (e.type_code IN ('goal', 'penalty_goal') AND e.team_id = m.guest_team_id)
                                            OR (e.type_code = 'own_goal' AND e.team_id = m.host_team_id))::int AS guest_score
                FROM matches m
                LEFT JOIN match_events e ON e.match_id = m.id
                GROUP BY m.id;
                """);

            // Tabela: wszystkie drużyny edycji (także bez meczów), tylko mecze zakończone,
            // 3/1/0 pkt. Pozycja wspólna dla równego dorobku (RANK).
            migrationBuilder.Sql("""
                CREATE VIEW v_league_standings AS
                WITH results AS (
                    SELECT m.league_id, m.host_team_id AS team_id, s.host_score AS scored, s.guest_score AS conceded
                    FROM matches m JOIN v_match_scores s ON s.match_id = m.id
                    WHERE m.status_code = 'finished'
                    UNION ALL
                    SELECT m.league_id, m.guest_team_id, s.guest_score, s.host_score
                    FROM matches m JOIN v_match_scores s ON s.match_id = m.id
                    WHERE m.status_code = 'finished'
                ), totals AS (
                    SELECT lt.league_id, lt.team_id, t.name AS team_name,
                           COUNT(r.team_id)::int                                AS played,
                           COUNT(*) FILTER (WHERE r.scored > r.conceded)::int   AS won,
                           COUNT(*) FILTER (WHERE r.scored = r.conceded)::int   AS drawn,
                           COUNT(*) FILTER (WHERE r.scored < r.conceded)::int   AS lost,
                           COALESCE(SUM(r.scored), 0)::int                      AS goals_for,
                           COALESCE(SUM(r.conceded), 0)::int                    AS goals_against
                    FROM league_teams lt
                    JOIN teams t ON t.id = lt.team_id
                    LEFT JOIN results r ON r.league_id = lt.league_id AND r.team_id = lt.team_id
                    GROUP BY lt.league_id, lt.team_id, t.name
                )
                SELECT league_id, team_id, team_name, played, won, drawn, lost, goals_for, goals_against,
                       goals_for - goals_against AS goal_difference,
                       won * 3 + drawn           AS points,
                       RANK() OVER (PARTITION BY league_id
                                    ORDER BY won * 3 + drawn DESC, goals_for - goals_against DESC, goals_for DESC)::int AS position
                FROM totals;
                """);

            // Klasyfikacja strzelców: bramki z gry i z karnych, bez samobójczych, tylko mecze zakończone.
            migrationBuilder.Sql("""
                CREATE VIEW v_top_scorers AS
                WITH goals AS (
                    SELECT m.league_id, e.player_id, COUNT(*)::int AS goals
                    FROM match_events e
                    JOIN matches m ON m.id = e.match_id
                    WHERE m.status_code = 'finished' AND e.type_code IN ('goal', 'penalty_goal')
                    GROUP BY m.league_id, e.player_id
                )
                SELECT g.league_id, g.player_id, p.first_name, p.last_name, g.goals,
                       RANK() OVER (PARTITION BY g.league_id ORDER BY g.goals DESC)::int AS position
                FROM goals g
                JOIN players p ON p.id = g.player_id;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW IF EXISTS v_top_scorers;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS v_league_standings;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS v_match_scores;");
            migrationBuilder.Sql("ALTER TABLE player_contracts DROP CONSTRAINT IF EXISTS ex_player_contracts_no_overlap;");
        }
    }
}
