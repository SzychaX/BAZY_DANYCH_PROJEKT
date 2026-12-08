-- =====================================================================
-- System zarządzania rozgrywkami piłkarskimi – model relacyjno-obiektowy
-- PostgreSQL 16
-- =====================================================================

-- ---------- TYPY ZŁOŻONE (COMPOSITE) ----------
CREATE TYPE dane_osobowe_t AS (
    imie        varchar(50),
    nazwisko    varchar(80),
    narodowosc  varchar(50)
);

CREATE TYPE wynik_meczu_t AS (
    gospodarze  smallint,
    goscie      smallint
);

CREATE TYPE czas_meczowy_t AS (
    minuta      smallint,
    doliczony   smallint
);

-- ---------- TYPY WYLICZENIOWE (ENUM) ----------
CREATE TYPE status_meczu_t AS ENUM ('zaplanowany', 'w trakcie', 'zakończony', 'odwołany');
CREATE TYPE kolor_kartki_t AS ENUM ('żółta', 'czerwona');

-- ---------- TABELE ----------
CREATE TABLE liga (
    id_ligi   serial PRIMARY KEY,
    nazwa     varchar(100) NOT NULL,
    kraj      varchar(60)  NOT NULL
);

CREATE TABLE sezon (
    id_sezonu    serial PRIMARY KEY,
    id_ligi      integer NOT NULL REFERENCES liga(id_ligi) ON DELETE CASCADE,
    nazwa        varchar(20) NOT NULL,
    data_start   date NOT NULL,
    data_koniec  date NOT NULL,
    CHECK (data_koniec > data_start)
);

CREATE TABLE kolejka (
    id_kolejki  serial PRIMARY KEY,
    id_sezonu   integer NOT NULL REFERENCES sezon(id_sezonu) ON DELETE CASCADE,
    numer       smallint NOT NULL CHECK (numer > 0),
    UNIQUE (id_sezonu, numer)
);

CREATE TABLE stadion (
    id_stadionu  serial PRIMARY KEY,
    nazwa        varchar(100) NOT NULL,
    miasto       varchar(60)  NOT NULL,
    pojemnosc    integer CHECK (pojemnosc > 0)
);

CREATE TABLE druzyna (
    id_druzyny   serial PRIMARY KEY,
    id_stadionu  integer REFERENCES stadion(id_stadionu),
    nazwa        varchar(100) NOT NULL,
    miasto       varchar(60)
);

CREATE TABLE zawodnik (
    id_zawodnika    serial PRIMARY KEY,
    dane            dane_osobowe_t NOT NULL,          -- typ złożony
    data_urodzenia  date NOT NULL,
    pozycja         varchar(30),
    CHECK ((dane).imie IS NOT NULL AND (dane).nazwisko IS NOT NULL)
);

CREATE TABLE kontrakt (
    id_kontraktu  serial PRIMARY KEY,
    id_zawodnika  integer NOT NULL REFERENCES zawodnik(id_zawodnika) ON DELETE CASCADE,
    id_druzyny    integer NOT NULL REFERENCES druzyna(id_druzyny),
    data_od       date NOT NULL,
    data_do       date,
    pensja        numeric(12,2) CHECK (pensja >= 0),
    CHECK (data_do IS NULL OR data_do > data_od)
);

CREATE TABLE mecz (
    id_meczu      serial PRIMARY KEY,
    id_kolejki    integer NOT NULL REFERENCES kolejka(id_kolejki) ON DELETE CASCADE,
    gospodarz_id  integer NOT NULL REFERENCES druzyna(id_druzyny),
    gosc_id       integer NOT NULL REFERENCES druzyna(id_druzyny),
    id_stadionu   integer REFERENCES stadion(id_stadionu),
    status        status_meczu_t NOT NULL DEFAULT 'zaplanowany',   -- ENUM
    wynik         wynik_meczu_t  NOT NULL DEFAULT ROW(0,0)::wynik_meczu_t,  -- typ złożony
    CHECK (gospodarz_id <> gosc_id),
    CHECK ((wynik).gospodarze >= 0 AND (wynik).goscie >= 0)
);

CREATE TABLE bramka (
    id_bramki     serial PRIMARY KEY,
    id_meczu      integer NOT NULL REFERENCES mecz(id_meczu) ON DELETE CASCADE,
    id_zawodnika  integer NOT NULL REFERENCES zawodnik(id_zawodnika),
    czas          czas_meczowy_t NOT NULL,            -- ten sam typ co w kartka
    typ           varchar(20) NOT NULL DEFAULT 'gol'
                  CHECK (typ IN ('gol', 'karny', 'samobój')),
    CHECK ((czas).minuta BETWEEN 0 AND 130 AND (czas).doliczony BETWEEN 0 AND 30)
);

CREATE TABLE kartka (
    id_kartki     serial PRIMARY KEY,
    id_meczu      integer NOT NULL REFERENCES mecz(id_meczu) ON DELETE CASCADE,
    id_zawodnika  integer NOT NULL REFERENCES zawodnik(id_zawodnika),
    czas          czas_meczowy_t NOT NULL,            -- ten sam typ co w bramka
    kolor         kolor_kartki_t NOT NULL,            -- ENUM
    CHECK ((czas).minuta BETWEEN 0 AND 130 AND (czas).doliczony BETWEEN 0 AND 30)
);

-- ---------- INDEKSY NA KLUCZACH OBCYCH ----------
CREATE INDEX ON sezon(id_ligi);
CREATE INDEX ON kolejka(id_sezonu);
CREATE INDEX ON kontrakt(id_zawodnika);
CREATE INDEX ON kontrakt(id_druzyny);
CREATE INDEX ON mecz(id_kolejki);
CREATE INDEX ON mecz(gospodarz_id);
CREATE INDEX ON mecz(gosc_id);
CREATE INDEX ON bramka(id_meczu);
CREATE INDEX ON bramka(id_zawodnika);
CREATE INDEX ON kartka(id_meczu);
CREATE INDEX ON kartka(id_zawodnika);

-- ---------- FUNKCJE NA TYPACH ZŁOŻONYCH ----------
-- 45+2'  zamiast 47'
CREATE FUNCTION formatuj_czas(c czas_meczowy_t) RETURNS text
LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN c.doliczony > 0
                THEN c.minuta || '+' || c.doliczony || ''''
                ELSE c.minuta || '''' END;
$$;

CREATE FUNCTION pelne_imie(d dane_osobowe_t) RETURNS text
LANGUAGE sql IMMUTABLE AS $$
    SELECT d.imie || ' ' || d.nazwisko;
$$;

CREATE FUNCTION wynik_tekst(w wynik_meczu_t) RETURNS text
LANGUAGE sql IMMUTABLE AS $$
    SELECT w.gospodarze || ':' || w.goscie;
$$;

-- ---------- WIDOKI ----------
-- Tabela ligowa liczona z wyników (3 pkt za zwycięstwo, 1 za remis)
CREATE VIEW tabela_ligowa AS
WITH wyniki AS (
    SELECT k.id_sezonu, m.gospodarz_id AS id_druzyny,
           (m.wynik).gospodarze AS zdobyte, (m.wynik).goscie AS stracone
    FROM mecz m JOIN kolejka k USING (id_kolejki)
    WHERE m.status = 'zakończony'
    UNION ALL
    SELECT k.id_sezonu, m.gosc_id,
           (m.wynik).goscie, (m.wynik).gospodarze
    FROM mecz m JOIN kolejka k USING (id_kolejki)
    WHERE m.status = 'zakończony'
)
SELECT w.id_sezonu,
       d.nazwa                                              AS druzyna,
       count(*)                                             AS mecze,
       count(*) FILTER (WHERE zdobyte > stracone)           AS zwyciestwa,
       count(*) FILTER (WHERE zdobyte = stracone)           AS remisy,
       count(*) FILTER (WHERE zdobyte < stracone)           AS porazki,
       sum(zdobyte)                                         AS bramki_zdobyte,
       sum(stracone)                                        AS bramki_stracone,
       sum(zdobyte) - sum(stracone)                         AS bilans,
       count(*) FILTER (WHERE zdobyte > stracone) * 3
         + count(*) FILTER (WHERE zdobyte = stracone)       AS punkty
FROM wyniki w JOIN druzyna d ON d.id_druzyny = w.id_druzyny
GROUP BY w.id_sezonu, d.nazwa;

-- Klasyfikacja strzelców (bez samobójów)
CREATE VIEW klasyfikacja_strzelcow AS
SELECT k.id_sezonu,
       z.id_zawodnika,
       pelne_imie(z.dane) AS zawodnik,
       count(*)           AS bramki
FROM bramka b
JOIN mecz m     ON m.id_meczu = b.id_meczu
JOIN kolejka k  ON k.id_kolejki = m.id_kolejki
JOIN zawodnik z ON z.id_zawodnika = b.id_zawodnika
WHERE b.typ <> 'samobój'
GROUP BY k.id_sezonu, z.id_zawodnika, z.dane;
