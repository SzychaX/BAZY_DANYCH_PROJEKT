# Aplikacja z relacyjną bazą danych

Serwis REST realizujący kontrakt API v1 na bazie PostgreSQL 16.
Stos: ASP.NET Core 10 (Minimal API), EF Core 10 + Npgsql, FluentValidation.

## Uruchomienie w kontenerach

```bash
cd relational
docker compose up -d --build --wait
```

| Usługa | Adres | Opis |
|---|---|---|
| `api` | http://localhost:8001 | API: `/api/v1/...`, `/health`, `/health/ready` |
| `db` | localhost:5433 | PostgreSQL, baza `football_relational`, użytkownik `football` |
| `migrator` | – | jednorazowo wykonuje migracje i wgrywa dane demonstracyjne do pustej bazy |

Hasło do bazy ustawia zmienna `RELATIONAL_DB_PASSWORD` (wzór w `.env.example`).
Domyślne hasło `football` nadaje się tylko do pracy lokalnej.
Porty są wystawione tylko na `127.0.0.1`.

### Podman zamiast Docker Desktop

```bash
export DOCKER_CONTEXT=podman-machine-default DOCKER_BUILDKIT=0 COMPOSE_BAKE=false
docker compose up -d --build --wait
```

## Uruchomienie lokalne (bez kontenera API)

```bash
docker compose up -d db
dotnet run --project src/Football.Relational.Api
```

Profil `Development` łączy się z bazą na `localhost:5433`.
Przy starcie wykonuje migracje i wgrywa dane demonstracyjne.
Dokumentacja OpenAPI jest wtedy pod http://localhost:8001/scalar.

Polecenie `dotnet run --project src/Football.Relational.Api -- migrate --seed` wykonuje tylko migracje i seed, po czym kończy działanie.

## Testy

```bash
dotnet test tests/Football.Relational.UnitTests
dotnet test tests/Football.Relational.IntegrationTests
```

Testy integracyjne startują własny kontener PostgreSQL (Testcontainers).
Pod Podmanem trzeba je uruchamiać z PowerShella:

```powershell
$env:DOCKER_HOST='npipe://./pipe/podman-machine-default'; $env:TESTCONTAINERS_RYUK_DISABLED='true'
dotnet test tests/Football.Relational.IntegrationTests
```

## Struktura

| Projekt | Zawartość |
|---|---|
| `Football.Relational.Domain` | encje, słowniki kodów i reguły dziedzinowe: czas meczu, minuty zawodników, kwoty |
| `Football.Relational.Infrastructure` | `FootballDbContext`, migracje, widoki raportowe, dane demonstracyjne |
| `Football.Relational.Api` | endpointy, walidacja, obsługa błędów zgodna z kontraktem |

### Co pilnuje baza danych

- **Klucze obce** (`ON DELETE RESTRICT`): usunięcie używanego rekordu kończy się `409 in_use`.
- **Złożone klucze obce:**
  - kolejka meczu należy do tej samej ligi co mecz;
  - gospodarz i gość są drużynami tej ligi.
- **Ograniczenia `CHECK`:**
  - poprawny czas zdarzenia (połowy 0–45 i 46–90, doliczony czas tylko w 45. i 90. minucie);
  - poprawne daty i kwoty;
  - gospodarz różny od gościa.
- **Ograniczenie `EXCLUDE`:** kontrakty jednego zawodnika nie nakładają się w czasie.
- **Unikalne indeksy:** kody, nazwy i numery kolejnych zdarzeń w meczu.
- **Widoki** `v_match_scores`, `v_league_standings` (`RANK()`) i `v_top_scorers`: z nich liczony jest wynik, tabela i lista strzelców.
- **Tabele słownikowe zamiast typów `ENUM`:** pozycje, typy zdarzeń, statusy, waluty i inne.

### Rozstrzygnięcia tam, gdzie kontrakt nie był jednoznaczny

- Wynik meczu jest zwracany jako `result: { hostScore, guestScore }` i liczony ze zdarzeń.
- Numer `sequence` jest wspólny dla zdarzeń i zmian w meczu. Powtórzenie numeru daje `409`.
- Nakładające się kontrakty zawodnika dają `409` z kodem `contract_overlap`.
- Filtr `teamId` na liście zawodników i trenerów oznacza kontrakt lub zatrudnienie obowiązujące dziś.
- Brak zapisanego końca połowy oznacza nominalny koniec, czyli 45. lub 90. minutę.
- Skład meczu ma postać `{ items: [{ teamId, playerId, starting }] }` i jest zastępowany w całości przez `PUT`.
- Zmiana drużyn w meczu, który ma już skład lub zdarzenia, daje `409 match_has_details`.
