# MongoDB dla rozgrywek piłkarskich

Robocza propozycja wspólnego interfejsu dla wszystkich baz znajduje się w [dokumencie kontraktu API](../docs/api-contract.md). Serwis implementuje część proponowanego API v1. Dokument pozostaje do uzgodnienia z zespołem.

## Struktura projektu

- `Program.cs` wybiera uruchomienie API, podgląd schematu lub inicjalizację bazy.
- `Api/` zawiera endpointy HTTP i obsługę błędów.
- `Application/` zawiera definicje kolekcji, powiązań oraz walidację dokumentów.
- `Infrastructure/Mongo/` zawiera schemat, inicjalizator i operacje na dokumentach MongoDB.

To jeden projekt .NET podzielony na katalogi. Walidacja i część zapytań listujących korzystają jeszcze bezpośrednio ze sterownika MongoDB.

Inicjalizator .NET 10 tworzy 10 kolekcji bez danych. Polecenia wykonaj z katalogu repozytorium.

```powershell
dotnet run --project nosql -- --preview
docker compose -f nosql/compose.yaml up -d --wait
dotnet run --project nosql -- --init
dotnet run --project nosql -- --urls http://localhost:8002
```

Pierwsze polecenie wypisuje walidatory, drugie uruchamia MongoDB, trzecie stosuje schemat i indeksy, a czwarte uruchamia API. Domyślne wartości zmiennych środowiskowych to MONGODB_URI=mongodb://127.0.0.1:27017 oraz MONGODB_DATABASE=football. Użyj dedykowanej bazy. Ponowne zastosowanie schematu zastępuje walidatory istniejących kolekcji bez usuwania dokumentów i nie sprawdza wstecznie istniejących danych. Duplikaty mogą uniemożliwić utworzenie indeksu unikalnego.

## API v1

Endpoint `GET /api/v1/info` sprawdza połączenie z MongoDB. Zasoby podstawowe `countries`, `competitions`, `seasons`, `leagues`, `stadiums`, `teams`, `players`, `coaches`, `referees` i `matches` obsługują listę oraz odczyt, utworzenie, zastąpienie i usunięcie rekordu. Listy zasobów podstawowych obsługują stronicowanie, wyszukiwanie i wybrane filtry. Identyfikatory są tekstem, a odpowiedzi są w zwykłym JSON.

Dostępne są również drużyny i kolejki ligi, tabela i klasyfikacja strzelców, historie zawodników i zatrudnienia trenerów, skład, końce połów, zmiany i zdarzenia meczu oraz statystyki zawodnika. Rezultat i raporty są wyliczane ze zdarzeń. Historia kontraktu jest chroniona przed usunięciem lub edycją, gdy jest używana w składzie meczu.

API jest w trakcie rozwoju. Nie ma logowania ani autoryzacji. Kontrole powiązań między dokumentami nie są transakcyjne, więc równoczesne operacje mogą naruszyć integralność. Niektóre reguły i formaty błędów mogą różnić się od backendu relacyjnego, a walidacja kolejności wejść i zejść zawodników nie jest kompletna. Nie wystawiać serwisu publicznie ani nie wykorzystywać do danych produkcyjnych.

Frontend domyślnie łączy się z API MongoDB przez proxy serwera deweloperskiego. Gdy API lub baza są wyłączone, przełącznik pokazuje MongoDB jako niedostępne. Dane demonstracyjne nie są wgrywane automatycznie.

### Testy integracyjne

Uruchom testy na osobnej, zainicjalizowanej bazie MongoDB. W dwóch terminalach PowerShell z katalogu repozytorium wykonaj

```powershell
$env:MONGODB_DATABASE = 'football_mongo_v1_tests'
dotnet run --project nosql -- --init
dotnet run --project nosql -- --urls http://127.0.0.1:5187
```

```powershell
./nosql/tests/basic-api.ps1
```

Skrypt tworzy i usuwa własne rekordy. Przy przerwaniu lub błędzie może pozostawić dane w bazie testowej.

## Wcześniejsze API

CRUD jest dostępny dla `/api/countries`, `/api/games`, `/api/seasons`, `/api/leagues`, `/api/stadiums` i `/api/teams`. Operacje GET, PUT i DELETE na pojedynczym dokumencie używają ścieżki `/api/{kolekcja}/{id}`. PUT wymaga całego dokumentu. Lista przyjmuje `search`, `page`, `pageSize`, `sort=name` i `direction=asc|desc`. Identyfikatory w żądaniach podaje się jako łańcuchy, daty w formacie ISO 8601. Odpowiedzi używają MongoDB Extended JSON, np. identyfikator ma postać `{"$oid":"..."}`. Przykład kraju dla POST to `{"name":"Polska","iso_code":"PL"}`. Pola i typy wszystkich dokumentów określa `--preview`; tablice takie jak `round` i `teams` należy podać także wtedy, gdy są puste.

Wcześniejsze API zachowano dla zgodności z poprzednimi uruchomieniami. Może ono zwracać inne formaty i nie obejmuje wszystkich reguł API v1.

## Zasady zapisu

- Wszystkie pola są wymagane. Puste historie zapisuj jako [], a nieznany koniec okresu jako date_to równe null.
- Dokumenty główne mają _id, elementy tablic mają id. Wszystkie te identyfikatory są typu ObjectId. Kwoty są typu Decimal128 i mają osobną walutę.
- games oznacza rozgrywki. W leagues para id_game i id_season jest unikalna. Numer i id kolejki są unikalne w obrębie ligi.
- matches.result zawiera host_score i guest_score. Przed pierwszym gwizdkiem wpisz 0 i 0. Status określa etap meczu.
- Walidatory sprawdzają typ referencji, a API sprawdza istnienie powiązanych dokumentów i wybrane reguły biznesowe.

## Rozszerzony model meczu

- leagues.teams zawiera identyfikatory uczestników edycji ligi. Drużyna ma city i founded_year, a kontrakt salary typu Decimal128.
- matches.referees to lista identyfikatorów sędziów. lineup zapisuje drużynę, zawodnika i informację starting. substitutions zawiera drużynę, zawodników schodzącego i wchodzącego, numer połowy i czas.
- period_ends przechowuje numer połowy i czas jej zakończenia. Czas ma pola minute oraz added, np. 45 i 2 oznacza 45+2. Planowane mecze mogą mieć puste tablice.
- incident przechowuje rodzaj zdarzenia (gol, karny, samobój, żółta, czerwona), drużynę zawodnika, zawodnika, opcjonalną asystę jako id_assist lub null, połowę, czas i opis. Przy samobóju id_team wskazuje drużynę zawodnika, a bramkę zalicza się przeciwnikowi.
- result pozostaje zapisanym polem. API v1 aktualizuje je razem ze zdarzeniami, a odpowiedzi i raporty wylicza ze zdarzeń. Statystyki obejmują zakończone mecze.
- Walidator bazy nie egzekwuje wszystkich reguł biznesowych. API sprawdza część z nich, zgodnie z ograniczeniami opisanymi wyżej.
- Przyjęto na razie model dwóch połów. Obsługa dogrywki i rzutów karnych wymaga dalszych ustaleń.

Bieżące walidatory można wyświetlić poleceniem --preview.

