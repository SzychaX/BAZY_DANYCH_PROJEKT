-- Dane przykładowe (fikcyjni zawodnicy)
INSERT INTO liga (nazwa, kraj) VALUES ('Ekstraklasa', 'Polska');
INSERT INTO sezon (id_ligi, nazwa, data_start, data_koniec) VALUES (1, '2025/2026', '2025-07-18', '2026-05-24');
INSERT INTO kolejka (id_sezonu, numer) VALUES (1, 1), (1, 2), (1, 3);

INSERT INTO stadion (nazwa, miasto, pojemnosc) VALUES
 ('Stadion Miejski', 'Białystok', 22000),
 ('Stadion Wojska Polskiego', 'Warszawa', 31000),
 ('Stadion Poznań', 'Poznań', 41000),
 ('Stadion Miejski Raków', 'Częstochowa', 5500);

INSERT INTO druzyna (id_stadionu, nazwa, miasto) VALUES
 (1, 'Jagiellonia Białystok', 'Białystok'),
 (2, 'Legia Warszawa', 'Warszawa'),
 (3, 'Lech Poznań', 'Poznań'),
 (4, 'Raków Częstochowa', 'Częstochowa');

INSERT INTO zawodnik (dane, data_urodzenia, pozycja) VALUES
 (ROW('Marek',     'Nowak',      'Polska')::dane_osobowe_t,    '1998-03-14', 'napastnik'),
 (ROW('Tomasz',    'Wiśniewski', 'Polska')::dane_osobowe_t,    '1999-07-02', 'pomocnik'),
 (ROW('Piotr',     'Kowalczyk',  'Polska')::dane_osobowe_t,    '1997-11-23', 'napastnik'),
 (ROW('Adam',      'Zieliński',  'Polska')::dane_osobowe_t,    '2001-01-09', 'obrońca'),
 (ROW('Jan',       'Kamiński',   'Polska')::dane_osobowe_t,    '1996-05-30', 'obrońca'),
 (ROW('Carlos',    'Rivera',     'Hiszpania')::dane_osobowe_t, '1995-09-12', 'pomocnik'),
 (ROW('Luka',      'Horvat',     'Chorwacja')::dane_osobowe_t, '2000-04-18', 'napastnik'),
 (ROW('Oleksandr', 'Melnyk',     'Ukraina')::dane_osobowe_t,   '1999-12-05', 'napastnik');

INSERT INTO kontrakt (id_zawodnika, id_druzyny, data_od, data_do, pensja) VALUES
 (1, 1, '2024-07-01', '2027-06-30', 45000),
 (2, 1, '2023-07-01', '2026-06-30', 38000),
 (3, 2, '2022-07-01', '2026-06-30', 52000),
 (4, 3, '2024-01-15', '2028-06-30', 30000),
 (5, 4, '2023-07-01', '2026-06-30', 33000),
 (6, 2, '2025-01-10', '2027-06-30', 60000),
 (7, 3, '2024-07-01', '2027-06-30', 48000),
 (8, 4, '2025-07-01', NULL,         41000);

INSERT INTO mecz (id_kolejki, gospodarz_id, gosc_id, id_stadionu, status, wynik) VALUES
 (1, 1, 2, 1, 'zakończony',  ROW(2,1)::wynik_meczu_t),
 (1, 3, 4, 3, 'zakończony',  ROW(1,1)::wynik_meczu_t),
 (2, 4, 1, 4, 'zakończony',  ROW(0,2)::wynik_meczu_t),
 (2, 2, 3, 2, 'zaplanowany', ROW(0,0)::wynik_meczu_t);

INSERT INTO bramka (id_meczu, id_zawodnika, czas, typ) VALUES
 (1, 1, ROW(12,0)::czas_meczowy_t, 'gol'),
 (1, 2, ROW(45,2)::czas_meczowy_t, 'gol'),     -- 45+2'
 (1, 3, ROW(78,0)::czas_meczowy_t, 'karny'),
 (2, 7, ROW(33,0)::czas_meczowy_t, 'gol'),
 (2, 8, ROW(90,3)::czas_meczowy_t, 'gol'),     -- 90+3'
 (3, 1, ROW(55,0)::czas_meczowy_t, 'gol'),
 (3, 1, ROW(71,0)::czas_meczowy_t, 'gol');

INSERT INTO kartka (id_meczu, id_zawodnika, czas, kolor) VALUES
 (1, 6, ROW(60,0)::czas_meczowy_t, 'żółta'),
 (2, 5, ROW(88,0)::czas_meczowy_t, 'czerwona'),
 (3, 8, ROW(30,0)::czas_meczowy_t, 'żółta');
