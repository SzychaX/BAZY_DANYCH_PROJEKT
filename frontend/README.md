# Frontend – wspólny dla wszystkich baz

Jedna aplikacja obsługuje trzy backendy z zadania:
- relacyjny,
- relacyjno-obiektowy,
- MongoDB.

Każdy z nich ma realizować kontrakt API v1. Bazę wybiera się przełącznikiem w nagłówku.
Wybrana baza jest częścią adresu (`/relational/teams`, `/mongodb/matches/...`), więc linki pokazują zawsze tę samą bazę.

Stos:
- React 19, TypeScript, Vite, Mantine;
- TanStack Query, React Router, react-hook-form;
- MSW, Vitest, Playwright.

## Uruchomienie

```bash
npm install
npm run dev        # http://localhost:5173
```

Serwer deweloperski działa jak bramka z kontraktu: przekierowuje `/db/{baza}/api/v1/...` do `/api/v1/...` właściwego backendu.

| Baza | Domyślny adres | Zmienna (np. w `.env.local`) |
|---|---|---|
| object-relational | http://localhost:8000 | `BACKEND_OBJECT_RELATIONAL_URL` |
| relational | http://localhost:8001 | `BACKEND_RELATIONAL_URL` |
| mongodb | http://localhost:8002 | `BACKEND_MONGODB_URL` |

## Konfiguracja baz: `public/config.json`

Plik jest wczytywany przy starcie aplikacji, więc zmiana nie wymaga przebudowy.
Każda baza ma jeden z trybów:

- `gateway` – zapytania idą na `/db/{key}/api/v1/...` pod adresem frontendu. Tak działa proxy serwera deweloperskiego i docelowa bramka.
- `direct` – zapytania idą bezpośrednio na `{directUrl}/api/v1/...`. Backend musi wtedy zezwalać na CORS.
- `mock` – dane testowe w przeglądarce (MSW). Ten tryb służy bazom, których serwis nie realizuje jeszcze kontraktu v1.

Obecnie bazy relacyjna i MongoDB działają w trybie `gateway`, a relacyjno-obiektowa w trybie `mock`.
Przed wybraniem MongoDB uruchom kontener bazy oraz backend zgodnie z [instrukcją MongoDB](../nosql/README.md). Gdy serwis relacyjno-obiektowy zacznie realizować v1, jego tryb można zmienić na `gateway`.

Przełącznik baz sprawdza `GET /api/v1/info` co 30 sekund i pokazuje stan każdej bazy:
- online,
- offline,
- „baza niezgodna”, gdy serwis zgłasza inną bazę niż oczekiwana. Zapis jest wtedy zablokowany.

## Polecenia

| Polecenie | Opis |
|---|---|
| `npm run typecheck` | kontrola typów |
| `npm run lint` | ESLint |
| `npm test` | testy jednostkowe i komponentów (Vitest + MSW) |
| `npm run e2e` | testy w przeglądarce (Playwright); standardowe scenariusze używają mocków, test integracji z MongoDB jest domyślnie pomijany |
| `npm run build` | build produkcyjny w `dist/` |

Przed pierwszym `npm run e2e` trzeba pobrać przeglądarkę: `npx playwright install chromium`.

### Test integracji frontendu z MongoDB

Test `e2e/mongodb-integration.spec.ts` zapisuje i usuwa rekord. Uruchamiaj go wyłącznie na wydzielonej bazie testowej. Najpierw uruchom MongoDB, a następnie w pierwszym terminalu PowerShell w katalogu głównym repozytorium wykonaj

```powershell
$env:MONGODB_DATABASE = 'football_mongo_frontend_tests'
dotnet run --project nosql -- --init
dotnet run --project nosql -- --urls http://127.0.0.1:5188
```

W drugim terminalu uruchom test

```powershell
cd frontend
$env:MONGODB_E2E = '1'
$env:BACKEND_MONGODB_URL = 'http://127.0.0.1:5188'
npx playwright test e2e/mongodb-integration.spec.ts
```

Test ustawia pozostałe bazy w trybie mock, sprawdza zapis w MongoDB i usuwa utworzony rekord. Jeżeli test zostanie przerwany przed otrzymaniem odpowiedzi z identyfikatorem, rekord może pozostać w bazie testowej.

## Struktura `src/`

| Katalog | Zawartość |
|---|---|
| `config/` | wczytywanie i walidacja `config.json` |
| `api/` | klient HTTP (limit czasu, błędy w formacie kontraktu), hooki zapytań kluczowane bazą |
| `database/` | przełącznik baz i stan połączenia |
| `resources/` | deklaratywny opis zasobów: pola, kolumny, filtry, sortowanie |
| `pages/` | ogólne strony listy, szczegółów i formularza oparte na opisie zasobu |
| `features/` | widoki specyficzne: tabela ligi, strzelcy, skład i zdarzenia meczu, historia zawodnika |
| `mocks/` | implementacja kontraktu v1 w pamięci (MSW), używana w trybie `mock` i w testach |
