-- Dane przykładowe (fikcyjni zawodnicy) dla środowiska deweloperskiego.
-- Drużyny i bramki odpowiadają danym bazy relacyjno-obiektowej (db/init/02_seed.sql),
-- uzupełnione o składy, zmiany i końce połów wymagane przez kontrakt v1.

INSERT INTO countries (id, name, iso_code) VALUES
 (1, 'Polska', 'PL'), (2, 'Hiszpania', 'ES'), (3, 'Chorwacja', 'HR'), (4, 'Ukraina', 'UA');

INSERT INTO competitions (id, name, country_id, tier) VALUES (1, 'Ekstraklasa', 1, 1);
INSERT INTO seasons (id, name, start_date, end_date) VALUES (1, '2026/2027', '2026-07-17', '2027-05-30');
INSERT INTO leagues (id, competition_id, season_id, name) VALUES (1, 1, 1, 'Ekstraklasa 2026/2027');
INSERT INTO rounds (id, league_id, number) VALUES (1, 1, 1), (2, 1, 2), (3, 1, 3);

INSERT INTO stadiums (id, name, city, capacity, country_id) VALUES
 (1, 'Stadion Miejski', 'Białystok', 22000, 1),
 (2, 'Stadion Wojska Polskiego', 'Warszawa', 31000, 1),
 (3, 'Stadion Poznań', 'Poznań', 41000, 1),
 (4, 'Stadion Miejski Raków', 'Częstochowa', 5500, 1);

INSERT INTO teams (id, name, city, founded_year, country_id, home_stadium_id) VALUES
 (1, 'Jagiellonia Białystok', 'Białystok', 1920, 1, 1),
 (2, 'Legia Warszawa', 'Warszawa', 1916, 1, 2),
 (3, 'Lech Poznań', 'Poznań', 1922, 1, 3),
 (4, 'Raków Częstochowa', 'Częstochowa', 1921, 1, 4);

INSERT INTO league_teams (league_id, team_id) VALUES (1, 1), (1, 2), (1, 3), (1, 4);

INSERT INTO players (id, first_name, last_name, birth_date, country_id) VALUES
 (1, 'Marek', 'Nowak', '1998-03-14', 1),
 (2, 'Tomasz', 'Wiśniewski', '1999-07-02', 1),
 (3, 'Piotr', 'Kowalczyk', '1997-11-23', 1),
 (4, 'Adam', 'Zieliński', '2001-01-09', 1),
 (5, 'Jan', 'Kamiński', '1996-05-30', 1),
 (6, 'Carlos', 'Rivera', '1995-09-12', 2),
 (7, 'Luka', 'Horvat', '2000-04-18', 3),
 (8, 'Oleksandr', 'Melnyk', '1999-12-05', 4),
 (9, 'Kacper', 'Lewandowski', '2003-02-21', 1),
 (10, 'Michał', 'Wójcik', '2002-08-11', 1),
 (11, 'Paweł', 'Kaczmarek', '2001-06-03', 1),
 (12, 'Bartosz', 'Mazur', '2004-10-27', 1);

INSERT INTO player_contracts (id, player_id, team_id, position_code, start_date, end_date, shirt_number, salary, currency_code) VALUES
 (1, 1, 1, 'forward', '2024-07-01', '2028-06-30', 9, 45000.00, 'PLN'),
 (2, 2, 1, 'midfielder', '2023-07-01', '2027-06-30', 8, 38000.00, 'PLN'),
 (3, 3, 2, 'forward', '2022-07-01', '2027-06-30', 11, 52000.00, 'PLN'),
 (4, 4, 3, 'defender', '2024-01-15', '2028-06-30', 4, 30000.00, 'PLN'),
 (5, 5, 4, 'defender', '2023-07-01', '2027-06-30', 5, 33000.00, 'PLN'),
 (6, 6, 2, 'midfielder', '2025-01-10', '2027-06-30', 10, 60000.00, 'PLN'),
 (7, 7, 3, 'forward', '2024-07-01', '2027-06-30', 7, 48000.00, 'PLN'),
 (8, 8, 4, 'forward', '2025-07-01', NULL, 19, 41000.00, 'PLN'),
 (9, 9, 1, 'midfielder', '2025-07-01', '2028-06-30', 21, NULL, NULL),
 (10, 10, 2, 'defender', '2025-07-01', '2028-06-30', 3, NULL, NULL),
 (11, 11, 3, 'goalkeeper', '2025-07-01', '2028-06-30', 1, NULL, NULL),
 (12, 12, 4, 'midfielder', '2025-07-01', '2028-06-30', 14, NULL, NULL);

INSERT INTO player_transfers (id, player_id, from_team_id, to_team_id, transfer_date, amount, currency_code) VALUES
 (1, 6, 3, 2, '2025-01-10', 1200000.00, 'EUR');

INSERT INTO player_injuries (id, player_id, injury_type_code, start_date, end_date, description) VALUES
 (1, 4, 'strain', '2026-03-02', '2026-03-30', 'Naciągnięcie mięśnia dwugłowego uda');

INSERT INTO coaches (id, first_name, last_name, birth_date, country_id) VALUES
 (1, 'Adrian', 'Siemieniec', '1992-03-24', 1),
 (2, 'Goncalo', 'Feio', '1990-02-01', 2);

INSERT INTO coach_employments (id, coach_id, team_id, role_code, start_date, end_date) VALUES
 (1, 1, 1, 'head_coach', '2023-04-01', NULL),
 (2, 2, 2, 'head_coach', '2024-01-01', '2025-06-30');

INSERT INTO referees (id, first_name, last_name, country_id) VALUES
 (1, 'Szymon', 'Marciniak', 1), (2, 'Tomasz', 'Kwiatkowski', 1), (3, 'Daniel', 'Stefański', 1);

INSERT INTO matches (id, league_id, round_id, stadium_id, host_team_id, guest_team_id, game_date, status_code) VALUES
 (1, 1, 1, 1, 1, 2, '2026-07-18 18:00:00+00', 'finished'),
 (2, 1, 1, 3, 3, 4, '2026-07-19 15:30:00+00', 'finished'),
 (3, 1, 2, 4, 4, 1, '2026-07-26 18:00:00+00', 'finished'),
 (4, 1, 2, 2, 2, 3, '2026-12-20 17:00:00+00', 'scheduled');

INSERT INTO match_referees (match_id, referee_id) VALUES (1, 1), (1, 2), (2, 3), (3, 1), (4, 2);

INSERT INTO match_period_ends (match_id, period, minute, added) VALUES
 (1, 1, 45, 2), (1, 2, 90, 4),
 (2, 1, 45, 1), (2, 2, 90, 3),
 (3, 1, 45, 0), (3, 2, 90, 2);

INSERT INTO match_lineups (match_id, team_id, player_id, is_starting) VALUES
 (1, 1, 1, true), (1, 1, 2, true), (1, 1, 9, false), (1, 2, 3, true), (1, 2, 6, true), (1, 2, 10, false),
 (2, 3, 4, true), (2, 3, 7, true), (2, 3, 11, false), (2, 4, 5, true), (2, 4, 8, true), (2, 4, 12, false),
 (3, 4, 5, true), (3, 4, 8, true), (3, 4, 12, false), (3, 1, 1, true), (3, 1, 2, true), (3, 1, 9, false);

INSERT INTO match_substitutions (id, match_id, team_id, player_out_id, player_in_id, period, minute, added, sequence) VALUES
 (1, 1, 1, 2, 9, 2, 70, 0, 5),
 (2, 3, 4, 8, 12, 2, 80, 0, 4);

INSERT INTO match_events (id, match_id, type_code, team_id, player_id, assist_player_id, period, minute, added, sequence, description) VALUES
 (1, 1, 'goal', 1, 1, 2, 1, 12, 0, 1, ''),
 (2, 1, 'goal', 1, 2, NULL, 1, 45, 2, 2, ''),
 (3, 1, 'yellow_card', 2, 6, NULL, 2, 60, 0, 3, 'Faul taktyczny'),
 (4, 1, 'penalty_goal', 2, 3, NULL, 2, 78, 0, 6, ''),
 (5, 2, 'goal', 3, 7, 4, 1, 33, 0, 1, ''),
 (6, 2, 'red_card', 4, 5, NULL, 2, 88, 0, 2, 'Brutalny faul'),
 (7, 2, 'goal', 4, 8, NULL, 2, 90, 3, 3, ''),
 (8, 3, 'yellow_card', 4, 8, NULL, 1, 30, 0, 1, ''),
 (9, 3, 'goal', 1, 1, NULL, 2, 55, 0, 2, ''),
 (10, 3, 'goal', 1, 1, 2, 2, 71, 0, 3, '');

-- Jawne identyfikatory nie przesuwają sekwencji kolumn IDENTITY, więc ustawiamy je ręcznie.
DO $$
DECLARE
    t text;
BEGIN
    FOREACH t IN ARRAY ARRAY['countries', 'competitions', 'seasons', 'leagues', 'rounds', 'stadiums', 'teams',
                             'players', 'player_contracts', 'player_transfers', 'player_injuries', 'coaches',
                             'coach_employments', 'referees', 'matches', 'match_substitutions', 'match_events']
    LOOP
        EXECUTE format('SELECT setval(pg_get_serial_sequence(%L, ''id''), (SELECT MAX(id) FROM %I))', t, t);
    END LOOP;
END $$;
