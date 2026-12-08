-- Uruchomienie:  docker compose exec db psql -U football -d football -f /demo/demo_queries.sql
-- lub wklejanie po kolei w:  docker compose exec db psql -U football -d football

-- 1. Odczyt pól typu złożonego
SELECT id_zawodnika, (dane).imie, (dane).nazwisko, (dane).narodowosc, pozycja FROM zawodnik;

-- 2. Funkcja na typie złożonym – pełne imię
SELECT pelne_imie(dane) FROM zawodnik WHERE (dane).narodowosc <> 'Polska';

-- 3. Wynik meczu jako jedno pole
SELECT d1.nazwa AS gospodarz, wynik_tekst(m.wynik) AS wynik, d2.nazwa AS gosc, m.status
FROM mecz m
JOIN druzyna d1 ON d1.id_druzyny = m.gospodarz_id
JOIN druzyna d2 ON d2.id_druzyny = m.gosc_id;

-- 4. Czas meczowy 45+2'
SELECT pelne_imie(z.dane) AS strzelec, formatuj_czas(b.czas) AS minuta, b.typ
FROM bramka b JOIN zawodnik z USING (id_zawodnika) WHERE b.id_meczu = 1 ORDER BY (b.czas).minuta;

-- 5. Zmiana jednego pola typu złożonego
UPDATE mecz SET wynik.gospodarze = 3 WHERE id_meczu = 1;
SELECT wynik_tekst(wynik) FROM mecz WHERE id_meczu = 1;
UPDATE mecz SET wynik.gospodarze = 2 WHERE id_meczu = 1;   -- cofnięcie

-- 6. ENUM: porównania i kolejność
SELECT status, count(*) FROM mecz GROUP BY status ORDER BY status;
SELECT enum_range(NULL::status_meczu_t);

-- 7. Widoki
SELECT * FROM tabela_ligowa ORDER BY punkty DESC, bilans DESC;
SELECT * FROM klasyfikacja_strzelcow ORDER BY bramki DESC;

-- 8. Walidacja – te polecenia powinny zakończyć się błędem
-- INSERT INTO kartka (id_meczu,id_zawodnika,czas,kolor) VALUES (1,1,ROW(10,0)::czas_meczowy_t,'niebieska');  -- zły ENUM
-- INSERT INTO bramka (id_meczu,id_zawodnika,czas) VALUES (1,1,ROW(200,0)::czas_meczowy_t);                    -- CHECK minuty
-- INSERT INTO mecz (id_kolejki,gospodarz_id,gosc_id) VALUES (1,1,1);                                          -- ta sama drużyna
