# Plan PZ: frontend (React) i backend z relacyjną bazą danych (.NET)

Gałąź: `PZ`. Zakres: zadanie PS 5-7, punkt 1 „Implementacja aplikacji z relacyjną bazą danych” oraz wspólny frontend dla wszystkich trzech baz.
Źródło prawdy: `docs/api-contract.md` (wersja 0.2). Plan niczego w nim nie zmienia. Tam, gdzie kontrakt czegoś nie określa, plan podaje propozycję i oznacza ją jako **[DO USTALENIA]**.

---

## 1. Stan wyjściowy repozytorium

| Element | Co jest | Wniosek dla planu |
| --- | --- | --- |
| `db/`, `app/`, `docker-compose.yml` | PostgreSQL 16 z typami COMPOSITE/ENUM (relacyjno-obiektowa), FastAPI na :8000, polskie nazwy, ręcznie ustawiany wynik | To część obiektowa. Nie ruszamy. Baza relacyjna musi się od niej wyraźnie różnić: zero typów złożonych i ENUM-ów, słowniki jako tabele, pełna normalizacja |
| `nosql/` | Inicjalizator .NET 10 + MongoDB 8, 10 kolekcji z walidatorami, bez API | Model danych Mongo jest najbliższy kontraktowi i pokrywa ten sam zakres (mecze, składy, zmiany, zdarzenia, historie). Model relacyjny odwzorowuje ten sam zakres |
| `api-contract.md` | Kontrakt v1, poza repo | Krok 0: dodać do `docs/` |
| Narzędzia lokalne | .NET SDK 10.0.300, Node 24, npm 11, Docker 29, Postman CLI | Wystarczą do całości |

Uwaga do kontraktu: tabela „Stan obecnych implementacji” podaje, że .NET+MongoDB ma `/api/countries` itd. W repozytorium jest tylko inicjalizator schematu. Warto to poprawić w kontrakcie przy najbliższej wersji.

---

## 2. Decyzje technologiczne

### Backend relacyjny

| Obszar | Wybór | Uzasadnienie |
| --- | --- | --- |
| Platforma | ASP.NET Core 10, Minimal API z grupami endpointów | Zgodne z resztą zespołu (.NET 10 w `nosql/`) |
| Baza | PostgreSQL 16, osobny kontener i wolumen | Ta sama wersja co reszta. Osobna instancja, bo kontrakt wymaga niezależnych serwisów |
| Dostęp do danych | EF Core 10 + Npgsql, migracje EF, konwencja `snake_case` (EFCore.NamingConventions) | CRUD przez LINQ |
| Raporty | Widoki SQL (tabela, strzelcy, wynik meczu) mapowane jako keyless entities, czytane przez EF lub surowy SQL | Pokazuje różne mechanizmy dostępu do bazy, czego dotyczy temat PS 5-7 |
| Walidacja | FluentValidation, błędy w formacie kontraktu `{code, message, errors}` | Kontrakt wymaga własnego formatu, a nie ProblemDetails |
| Dokumentacja | `Microsoft.AspNetCore.OpenApi` + Scalar UI w trybie Development | Porównanie z `docs/openapi/v1.yaml` |
| Testy | xUnit, FluentAssertions, Testcontainers (PostgreSQL), `WebApplicationFactory` | Testy integracyjne na prawdziwym PostgreSQL, bez bazy w pamięci |
| Logi | Wbudowane `ILogger`, logi strukturalne | Bez haseł, identyfikatorów sesji i connection stringów |

### Frontend

| Obszar | Wybór |
| --- | --- |
| Szkielet | Vite + React 19 + TypeScript (strict) |
| Routing | React Router (data router) |
| Dane z serwera | TanStack Query, z bazą jako pierwszym elementem każdego klucza |
| Formularze | react-hook-form + zod |
| UI | Mantine (tabele, formularze, daty, polska lokalizacja, dostępność) |
| Typy API | Generowane z `docs/openapi/v1.yaml` przez `openapi-typescript`. Do czasu powstania specyfikacji ręczne typy w jednym module |
| Mock API | MSW: implementacja kontraktu v1 w pamięci, osobno dla każdej bazy. Pozwala pracować przed gotowością backendów |
| Testy | Vitest + React Testing Library + MSW, Playwright dla e2e |
| Jakość | ESLint, Prettier, `tsc --noEmit` w CI |

---

## 3. Docelowa struktura repozytorium (tylko nowe elementy)

```
docs/
  api-contract.md              kopia kontraktu (krok 0)
  openapi/v1.yaml              specyfikacja maszynowa po akceptacji kontraktu
  PLAN-PZ.md                   ten plan
contract-tests/
  football-v1.postman_collection.json   testy zgodności, wspólne dla 3 backendów
  env.relational.json / env.object-relational.json / env.mongodb.json
relational/
  compose.yaml                 name: football-relational, Postgres 127.0.0.1:5433, API 127.0.0.1:8001
  README.md
  Football.Relational.slnx
  src/Football.Relational.Api/          Program.cs, Endpoints/, Contracts/ (DTO), Validation/, Errors/, Auth/, Paging/
  src/Football.Relational.Domain/       reguły bez zależności od bazy: czas meczu, minuty, punktacja, kolejność tabeli
  src/Football.Relational.Infrastructure/  DbContext, konfiguracje encji, migracje, widoki SQL, seed
  tests/Football.Relational.UnitTests/
  tests/Football.Relational.IntegrationTests/
frontend/
  public/config.json           adresy baz i tryb (bez przebudowy)
  src/app/                     providery, router, layout
  src/api/                     klient HTTP, typy, mapowanie błędów, endpointy per zasób
  src/database/                kontekst wybranej bazy, przełącznik, /info
  src/auth/                    sesja, logowanie, strażnicy ról
  src/components/              DataTable, Pagination, SearchBox, ConfirmDialog, ErrorAlert, pola formularzy
  src/features/<zasób>/        listy, szczegóły, formularze
  src/mocks/                   MSW
  e2e/                         Playwright
.github/workflows/             relational.yml, frontend.yml
```

Porty zgodne z kontraktem: obiektowa :8000, relacyjna :8001, MongoDB :8002. Postgres relacyjny na 5433, bo 5432 zajmuje baza obiektowa. Kontenery bindujemy do `127.0.0.1`, tak jak w `nosql/compose.yaml`.

---

## 4. Model relacyjny (PostgreSQL)

Zasady: tabele i kolumny po angielsku w `snake_case`, klucze `bigint GENERATED ALWAYS AS IDENTITY`, wszystkie FK `ON DELETE RESTRICT` (kontrakt: usunięcie powiązanego rekordu daje 409), indeks na każdym FK, ograniczenia w bazie dublują walidację aplikacji. Baza jest ostatnią linią obrony, a aplikacja daje czytelne komunikaty.

### Słowniki (tabele zamiast ENUM)

`positions`, `injury_types`, `coach_roles`, `match_statuses`, `event_types`, `currencies` (kolumna `code` jako PK + `name_pl`). Wartości z kontraktu: `goalkeeper…other`, `fracture…other`, `head_coach…other`, `scheduled…cancelled`, `goal, penalty_goal, own_goal, yellow_card, red_card`, `PLN, EUR`. Dodanie wartości to INSERT, a nie zmiana schematu. To świadoma różnica wobec bazy obiektowej.

### Tabele

| Tabela | Kolumny i ograniczenia |
| --- | --- |
| countries | name NOT NULL, iso_code `char(2)` UNIQUE, CHECK `iso_code ~ '^[A-Z]{2}$'` |
| competitions | name, country_id FK, tier CHECK > 0 |
| seasons | name, start_date, end_date, CHECK end_date >= start_date |
| leagues | competition_id FK, season_id FK, name, UNIQUE(competition_id, season_id) |
| stadiums | name, city, capacity NULL CHECK > 0, country_id FK |
| teams | name, city, founded_year CHECK >= 1800 (górna granica w aplikacji, bo zależy od daty), country_id FK, home_stadium_id NULL FK |
| league_teams | PK(league_id, team_id) |
| rounds | league_id FK, number CHECK > 0, UNIQUE(league_id, number), UNIQUE(league_id, id) jako cel złożonego FK |
| players, coaches | first_name, last_name, birth_date, country_id FK |
| referees | first_name, last_name, country_id FK |
| contracts | player_id, team_id, position_code FK, start_date, end_date NULL, shirt_number NULL CHECK 1–99, salary `numeric(12,2)` NULL CHECK >= 0, currency_code NULL FK, CHECK (salary IS NULL) = (currency_code IS NULL), CHECK end_date >= start_date, **EXCLUDE USING gist (player_id WITH =, daterange(start_date, end_date, '[]') WITH &&)** (rozszerzenie `btree_gist`). Brak nakładania się okresów egzekwuje sama baza |
| transfers | player_id, from_team_id, to_team_id, CHECK from <> to, transfer_date, amount `numeric(12,2)` NULL, currency_code NULL, CHECK obie null albo obie podane |
| injuries | player_id, injury_type_code FK, start_date, end_date NULL, description NOT NULL DEFAULT '' |
| coach_employments | coach_id, team_id, role_code FK, start_date, end_date NULL |
| matches | league_id, round_id, stadium_id, host_team_id, guest_team_id, game_date `timestamptz`, status_code FK. FK (league_id, round_id) → rounds(league_id, id), FK (league_id, host_team_id) i (league_id, guest_team_id) → league_teams, CHECK host <> guest. Kolejka i drużyny muszą należeć do tej samej edycji i baza to wymusza |
| match_referees | PK(match_id, referee_id) |
| match_lineups | PK(match_id, player_id), team_id, is_starting |
| substitutions | match_id, team_id, player_out_id, player_in_id, period, minute, added, sequence |
| match_events | match_id, type_code FK, team_id, player_id, assist_player_id NULL, period, minute, added, sequence, description |
| match_period_ends | PK(match_id, period), minute, added |

Czas meczu jako trzy kolumny z CHECK (sekcja 5 kontraktu): `period IN (1,2)`; w połowie 1 `minute BETWEEN 0 AND 45`, w połowie 2 `BETWEEN 46 AND 90`; `added >= 0`; `added > 0` tylko przy 45 albo 90. `sequence > 0`, UNIQUE(match_id, sequence) **[DO USTALENIA: czy numeracja jest wspólna dla zdarzeń i zmian]**.

Reguły zbyt złożone na CHECK (zawodnik należy do drużyny grającej w meczu, zdarzenie nie wypada po końcu połowy, asystent z tej samej drużyny, mecz musi być `finished`, by trafić do tabeli) sprawdza warstwa aplikacji w transakcji.

### Widoki

- `v_match_scores`: wynik liczony ze zdarzeń (`goal` i `penalty_goal` dla drużyny zawodnika, `own_goal` dla przeciwnika). Wynik nigdy nie jest zapisywany. W ten sposób kontrakt jest spełniony z definicji.
- `v_league_standings`: LEFT JOIN od `league_teams`, więc drużyny bez meczów też są w tabeli. Tylko mecze `finished`. 3/1/0 pkt. Pozycja przez `RANK()` po (points, goal_difference, goals_for), a sortowanie wyświetlania dodatkowo po nazwie i id.
- `v_top_scorers`: gole bez samobójczych, z zakończonych meczów, `RANK()` ex aequo.

### Dane startowe

Skrypt seed z tymi samymi fikcyjnymi danymi co `db/init/02_seed.sql` (Ekstraklasa 2025/2026, 4 drużyny, 8 zawodników), uzupełniony o kraje, rozgrywki, składy, zmiany i końce połów. Ułatwi porównanie wyników trzech baz w testach zgodności. Seed ładowany wyłącznie w środowisku deweloperskim.

---

## 5. Backend relacyjny: konwencje wspólne (pierwsza pionowa ścieżka)

1. **Identyfikatory**: w bazie `bigint`, w JSON łańcuch. Id, którego nie da się sparsować, zwraca 404 (identyfikator jest nieprzezroczysty, więc „abc” po prostu nie istnieje). Zły format id w treści żądania zwraca 400.
2. **JSON**: camelCase, `DateOnly` → `YYYY-MM-DD`, `DateTimeOffset` → ISO 8601 z `Z`, kwoty jako string z regexem `^\d{1,10}\.\d{2}$`. Wszystkie pola są zawsze obecne, także null (`JsonIgnoreCondition.Never`). Nieznane pola w żądaniu są odrzucane (400).
3. **Normalizacja wejścia**: trim nazw i opisów, puste nazwy dają 400, `isoCode` wielkimi literami.
4. **Błędy**: jeden `IExceptionHandler` i filtr walidacji. Mapowanie SQLSTATE: 23505 → 409 `conflict`, 23503 przy DELETE → 409 `in_use`, 23503 przy zapisie → 400 `validation_error` z polem, 23P01 (nakładające się kontrakty) → 409 `contract_overlap` **[DO USTALENIA: 400 czy 409]**, 23514 → 400, niedostępna baza → 503 `database_unavailable`, reszta → 500 bez szczegółów technicznych. Stabilne kody błędów w jednej klasie stałych.
5. **Listy**: wspólny `PageRequest` (page ≥ 1, pageSize 1–100, domyślnie 20), biała lista pól `search`, `sort` i filtrów dla każdej listy zgodnie z tabelą w sekcji 6 kontraktu, `id` zawsze jako ostatni klucz sortowania. Wyszukiwanie przez `ILIKE '%…%'` z escapowaniem `%` i `_`. Obsługa diakrytyków (np. `unaccent`) dopiero po ustaleniu w testach zgodności **[DO USTALENIA]**.
6. **Zapis**: POST → 201 + `Location` + zasób; PUT zastępuje całość → 200; DELETE → 204. Operacje wieloetapowe (PUT składu, PUT końców połów, zdarzenie z walidacją końca połowy) w jednej transakcji. Tam, gdzie liczy się kolejność odczytu i zapisu, poziom izolacji `REPEATABLE READ` albo `SELECT … FOR UPDATE` na meczu.
7. **`GET /api/v1/info`** → `{"database":"relational","apiVersion":"v1"}`. Do tego `GET /health` (liveness) i `/health/ready` (połączenie z bazą), poza `/api/v1` i bez autoryzacji.
8. **Uwierzytelnianie** (sekcje 3–4 kontraktu): backend nie obsługuje haseł ani sesji. Własny `AuthenticationHandler` czyta tożsamość (`X-User-Id`, `X-User-Role`) wyłącznie od zaufanej bramki, potwierdzonej wspólnym sekretem w nagłówku albo siecią wewnętrzną **[DO USTALENIA z autorem bramki: nazwy nagłówków i sposób zaufania]**. Polityki: `reader` (każdy zalogowany) dla GET, `admin` dla zapisu. 401 i 403 w formacie błędów kontraktu. W środowisku Development opcjonalny przełącznik `Auth:DevIdentity` (np. admin), niedostępny w innych środowiskach.
9. **CORS**: tylko w trybie bezpośrednim dla `http://localhost:5173` w Development. W trybie z bramką CORS nie jest potrzebny.
10. **Migracje**: uruchamiane osobnym poleceniem (`dotnet ef database update` albo bundle `efbundle` jako usługa `migrator` w compose), nie automatycznie przy starcie API.
11. **Konfiguracja**: connection string ze zmiennych środowiskowych. Hasła tylko w `.env` (w `.gitignore`), a w repo `.env.example`.

---

## 6. Backend relacyjny: endpointy w kolejności wdrażania

Każdy etap kończy się testami integracyjnymi dla ścieżek poprawnych i błędnych (400, 404, 409).

1. **Szkielet + kraje** jako wzorzec: info, health, błędy, stronicowanie, auth, pełny CRUD `/countries`. Pozostałe zasoby kopiują ten wzorzec.
2. **Zasoby podstawowe**: competitions, seasons, leagues, stadiums, teams, players, coaches, referees. Filtry z sekcji 6 kontraktu (np. `teams?leagueId=`, `players?teamId=` przez aktualny kontrakt **[DO USTALENIA: „aktualny” na dziś czy kiedykolwiek]**).
3. **Ligi**: `/leagues/{id}/teams` (GET/POST/DELETE, 409 gdy drużyna ma mecze w edycji), `/rounds` (CRUD, 409 gdy kolejka ma mecze), `/standings`, `/top-scorers`.
4. **Historie**: kontrakty, transfery i kontuzje zawodnika, zatrudnienia trenera. Zasób zagnieżdżony pod innym rodzicem daje 404.
5. **Mecze**: CRUD z `refereeIds` i wyliczanym `score` (tylko do odczytu). Następnie `lineup` (PUT całości), `substitutions`, `events`, `period-ends`. DELETE meczu daje 409, gdy istnieją skład, zmiany lub zdarzenia.
6. **Statystyki zawodnika**: występy, minuty, bramki, asysty, kartki z meczów `finished`, filtr `leagueId` i `teamId`.

Algorytm minut (`Football.Relational.Domain`, czyste funkcje z testami jednostkowymi): oś ciągła; `t(period=1, m, a) = m + a`; koniec 1. połowy `E1 = 45 + a1`; `t(period=2, m, a) = E1 + (m - 45) + a`; wejście = 0 dla podstawowego składu albo czas zmiany; zejście = zmiana, czerwona kartka albo `E2`; minuty = zejście − wejście. Remisy czasowe rozstrzyga `sequence`. Bez zapisanych końców połów minut nie liczymy i zwracamy null **[DO USTALENIA]**.

---

## 7. Luki w kontrakcie: propozycje formatów do OpenAPI

Kontrakt nie podaje kształtu kilku odpowiedzi. Proponuję je zespołowi przed implementacją. Nic nie zostanie wdrożone bez akceptacji.

- **Mecz (odpowiedź)**: pola wejściowe + `id`, `score: {host, guest}` (zawsze liczby, 0:0 przed bramkami).
- **Skład**: `PUT/GET /lineup` → `{"items":[{"teamId","playerId","starting":true}]}`.
- **Końce połów**: `{"items":[{"period":1,"time":{"minute":45,"added":2}}]}`.
- **Zmiana**: `teamId, playerOutId, playerInId, period, time, sequence`.
- **Strzelcy**: `{"items":[{"position","playerId","playerName","teamId","teamName","goals"}]}`.
- **Statystyki**: `{"playerId","appearances","minutes","goals","assists","yellowCards","redCards"}`.
- **Listy zagnieżdżone** (kontrakty, zdarzenia, kolejki): ten sam kształt `{items,page,pageSize,total}` czy samo `{items}`?
- **Brak GET pojedynczego** zatrudnienia, zmiany i zdarzenia: dodać dla symetrii?
- **„Nazwa sezonu w ramach tych samych rozgrywek jest unikalna”** przy edycji ligi: rozumiem jako UNIQUE(competition_id, name). Do potwierdzenia.

---

## 8. Frontend: architektura obsługi wielu baz

### Zasada

Frontend rozmawia **wyłącznie z kontraktem v1**. Nie ma adapterów do starych API (`/zawodnicy`, Mongo Extended JSON), zgodnie z kontraktem: „Nie należy kierować frontendu bezpośrednio na projektowane ścieżki przed ich wdrożeniem”. Dopóki backend nie spełnia v1, frontend pokazuje go jako niedostępny, a do pracy służą mocki MSW.

### Konfiguracja (`public/config.json`, ładowany przed renderem)

```json
{
  "mode": "gateway",
  "databases": [
    { "key": "object-relational", "label": "Relacyjno-obiektowa", "directUrl": "http://localhost:8000" },
    { "key": "relational",        "label": "Relacyjna",           "directUrl": "http://localhost:8001" },
    { "key": "mongodb",           "label": "MongoDB",             "directUrl": "http://localhost:8002" }
  ],
  "defaultDatabase": "relational"
}
```

- `mode: "gateway"` → `/db/{key}/api/v1/...` i `/api/v1/auth/...` na tym samym origin (docelowo, sekcja 1 propozycji).
- `mode: "direct"` → `directUrl + /api/v1/...` (testy pojedynczych serwisów, wymaga CORS w Development).
- `mode: "mock"` → MSW w przeglądarce.

### Przełącznik bazy

- Baza jest **częścią URL**: `/:db/teams`, `/:db/matches/42`. Zawsze wiadomo, z którą bazą pracuje ekran, a link prowadzi do konkretnej bazy. Nieznany `db` przekierowuje na domyślną.
- Przełącznik w nagłówku (Select z kolorowym znacznikiem bazy i statusem z `GET /info`: online / offline / niezgodna wersja). Ostatni wybór zapamiętany w `localStorage`.
- Zmiana bazy przenosi do **listy tej samej sekcji** (`/mongodb/teams`), bez id, bo identyfikatory są lokalne dla bazy. Formularz z niezapisanymi zmianami pyta o potwierdzenie.
- **Operacja nie migruje**: klient HTTP dostaje `db` jako argument w chwili wywołania, a nie z globalnego stanu w chwili wysłania. Mutacja jest wiązana z bazą, w której otwarto formularz. Jeśli w trakcie zmieniono bazę, zapis idzie do bazy oryginalnej albo zostaje zablokowany z komunikatem (wybieram blokadę, bo jest bezpieczniejsza).
- Cache TanStack Query: klucz `[db, zasób, parametry]`, więc dane baz się nie mieszają. Przy przełączeniu anulowane są zapytania poprzedniej bazy.
- Weryfikacja: odpowiedź `/info.database` musi równać się wybranemu kluczowi. Przy niezgodności (zła konfiguracja bramki) pojawia się ostrzeżenie i blokada zapisu.

### Klient HTTP (`src/api`)

- `fetch` z `credentials: "include"`, nagłówek CSRF dla metod zmieniających stan (mechanizm uzgodnić z autorem usługi kont), timeout przez `AbortController`.
- Jeden typ `ApiError {status, code, message, errors}`. 400 mapuje `errors` na pola formularza (`setError`), 401 przekierowuje na logowanie z powrotem pod bieżący adres, 403 pokazuje „Brak uprawnień”, 404 „Nie istnieje w wybranej bazie”, 409 pokazuje komunikat serwera, 503 baner „Baza niedostępna” z ponowieniem, 500 komunikat ogólny.
- Brak ponawiania mutacji. Zapytania GET ponawiane raz, tylko dla 503 i błędów sieci.

### Ekrany

| Obszar | Ekrany |
| --- | --- |
| Wspólne | Logowanie, layout z menu, przełącznik bazy, profil (`/auth/me`), 404 |
| Słowniki i podstawowe | Lista, szczegóły, formularz dla: krajów, rozgrywek, sezonów, lig, stadionów, drużyn, zawodników, trenerów, sędziów. Lista z wyszukiwaniem, filtrami (selecty ładowane z API wybranej bazy), sortowaniem i stronicowaniem w URL (`?page=&search=`) |
| Liga | Zakładki: drużyny (dodaj/usuń), kolejki, terminarz (mecze z filtrem kolejki), tabela, strzelcy |
| Zawodnik | Zakładki: dane, kontrakty, transfery, kontuzje, statystyki (filtr ligi i drużyny) |
| Trener | Dane, historia zatrudnienia |
| Mecz | Nagłówek z wynikiem (wyliczonym), sędziowie, edytor składu (dwie kolumny: gospodarz i gość, podstawowy/rezerwowy), zmiany, zdarzenia (oś czasu z `45+2'`), końce połów |
| Admin | Użytkownicy i role (`/api/v1/users`). Widoczne tylko dla roli `admin` |

Rola `user` nie widzi przycisków zapisu. To tylko wygoda, uprawnienia egzekwuje backend.

Formularz edycji zawsze pobiera świeżą wersję rekordu (kontrakt, sekcja 6), a PUT wysyła **wszystkie** pola wejściowe. Kwoty są edytowane jako tekst z maską i nigdy nie przechodzą przez `number`. Daty z godziną w UI pokazujemy w strefie lokalnej, a wysyłamy w UTC (`Z`).

### Generyczne komponenty

`ResourceList` (konfiguracja kolumn, pól wyszukiwania i filtrów z jednej definicji per zasób), `ResourceForm`, `ConfirmDelete` (obsługa 409 „rekord jest używany”), `ReferenceSelect` (wyszukujący select do FK, zawsze w ramach wybranej bazy). Dzięki temu 9 zasobów podstawowych to głównie konfiguracja.

### Jakość UI

Polski interfejs (teksty w jednym module), dostępność (etykiety, focus, nawigacja klawiaturą, kontrast), responsywność do tabletu, stany ładowania, pusty i błędu na każdym ekranie.

---

## 9. Uwierzytelnianie: podział pracy

Kontrakt proponuje wspólną usługę kont (osobny PostgreSQL, Argon2id, sesja w ciasteczku HttpOnly) i bramkę na adresie frontendu. Nie jest przypisane, kto je robi **[DO USTALENIA w zespole]**. Mój zakres w każdym wariancie:

- backend relacyjny przyjmuje tożsamość od bramki (pkt 5.8),
- frontend: logowanie, wylogowanie, `/me`, ochrona tras, ekran użytkowników.

Jeśli zespół przydzieli mi usługę kont i bramkę, propozycja to .NET 10: usługa kont z ASP.NET Core + Npgsql, Argon2id (`Konscious.Security.Cryptography` albo `Isopoh.Cryptography.Argon2`), ochrona przed atakiem brute-force przez `RateLimiter`, a bramka na YARP (routing `/db/{key}/…`, sprawdzanie sesji, usuwanie nagłówków tożsamości od klienta). Byłyby to osobne fazy po fazie R6. Do tego czasu frontend używa mocków MSW dla `/auth`.

---

## 10. Testy i zgodność

| Poziom | Narzędzie | Zakres |
| --- | --- | --- |
| Domena | xUnit | czas meczu, minuty, punktacja, kolejność tabeli, walidacja kwot i czasu |
| Integracja backendu | Testcontainers + WebApplicationFactory | każdy endpoint: poprawny zapis, 400 z polami, 404, 409, ograniczenia bazy (EXCLUDE, FK złożone), stronicowanie i sortowanie |
| **Zgodność kontraktu** | kolekcja Postman + Postman CLI | ten sam zestaw dla 3 backendów (zmienne środowiskowe per baza). Sprawdza kształt JSON, kody, nagłówek Location, null w odpowiedziach, sortowanie z id |
| Frontend jednostkowo | Vitest + RTL + MSW | klient HTTP (mapowanie błędów, wiązanie operacji z bazą), formularze, przełącznik |
| E2E | Playwright | logowanie, CRUD drużyny, przełączenie bazy w trakcie edycji, mecz od składu do tabeli |

CI (GitHub Actions, uruchamiane dla zmian w `relational/` i `frontend/`): build, testy, `tsc`, lint, build frontu. Testy zgodności uruchamiane ręcznie lub nocą, gdy backendy są dostępne.

---

## 11. Harmonogram faz

Każda faza to osobne commity na `PZ`. Po fazach R2, R5 i F3 warto zrobić PR do `main` przez przegląd zespołu, żeby nie trzymać jednej ogromnej gałęzi.

| Faza | Zakres | Gotowe, gdy |
| --- | --- | --- |
| **0** | `docs/api-contract.md` w repo, lista pytań **[DO USTALENIA]** do zespołu, szkic `docs/openapi/v1.yaml` | Zespół odpowiedział na pytania z sekcji 7 i 9 |
| **R1** | `relational/compose.yaml`, migracja schematu, słowniki, widoki, seed | `docker compose up` stawia bazę, testy ograniczeń przechodzą |
| **R2** | Szkielet API + konwencje + `/info`, `/health` + CRUD krajów + auth z bramki | Testy integracyjne krajów zielone, OpenAPI generowane |
| **R3** | Pozostałe zasoby podstawowe | Wszystkie listy z filtrami i sortowaniem zgodnymi z kontraktem |
| **R4** | Ligi, drużyny edycji, kolejki, tabela, strzelcy | Tabela zgodna z regułami sekcji 5 kontraktu, także dla drużyn bez meczów |
| **R5** | Historie zawodnika i trenera | Nakładające się kontrakty odrzucane przez bazę i mapowane na błąd kontraktu |
| **R6** | Mecze, skład, zmiany, zdarzenia, końce połów, wynik, statystyki | Scenariusz pełnego meczu w testach integracyjnych daje poprawny wynik, tabelę i minuty |
| **F1** | Szkielet Vite, config.json, routing `/:db`, przełącznik, klient HTTP, MSW dla 3 baz | Przełączanie działa na mockach, testy klienta zielone |
| **F2** | Generyczne komponenty + 9 zasobów podstawowych | CRUD na mockach i na backendzie relacyjnym |
| **F3** | Ligi, zawodnik, trener, mecz | Pełny przepływ meczu w UI |
| **F4** | Logowanie, role, ekran użytkowników, tryb gateway | Działa z bramką (lub jej mockiem) |
| **F5** | E2E, dostępność, dopracowanie, README | Playwright zielony na relacyjnej i mockach pozostałych |
| **Z** | Testy zgodności Postman na 3 backendach | Raport różnic przekazany zespołowi |

Fazy R i F mogą iść równolegle: F1–F2 na mockach, potem kolejne ekrany podpinane pod gotowe etapy R.

---

## 12. Ryzyka

| Ryzyko | Jak ograniczam |
| --- | --- |
| Kontrakt v0.2 może się zmienić | Najpierw OpenAPI, typy frontu generowane z niego, a testy zgodności łapią rozjazdy |
| Inne backendy nie zdążą z v1 | Frontend działa na mockach MSW, przełącznik pokazuje „niedostępna” zamiast się psuć |
| Brak właściciela usługi kont i bramki | Sekcja 9: backend i front są gotowe na oba warianty, decyzja w fazie 0 |
| Rozbieżności wyszukiwania (diakrytyki, sortowanie po polsku) między bazami | Ustalenie w testach zgodności, w PostgreSQL ewentualnie kolacja ICU `pl-PL` dla sortowania |
| Konflikt portów z bazą obiektową | Postgres relacyjny na 5433, API na 8001, osobna nazwa projektu compose |
