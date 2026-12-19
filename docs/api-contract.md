# Roboczy kontrakt API aplikacji piłkarskiej

**Status: propozycja do uzgodnienia z zespołem, wersja 0.2.** Dokument jest projektem wspólnego interfejsu. Opisane endpointy i przykłady nie oznaczają, że są już zaimplementowane. Nie wymagamy zmiany istniejącego API przed ustaleniami.

## Cel i wybór bazy

Frontend korzysta z jednego zestawu operacji i formatu danych. Proponujemy trzy niezależne serwisy HTTP, po jednym dla każdej bazy. Przełącznik w aplikacji zmienia adres serwisu dla kolejnych żądań. Przy rozpoczęciu operacji frontend zapamiętuje wybraną bazę i nie przenosi rozpoczętej operacji do innego serwisu. Zmiana bazy nie synchronizuje danych.

Adresy lokalne są przykładowe i można je ustalić w konfiguracji frontendu.

| Baza | Przykładowy adres |
| --- | --- |
| Relacyjno-obiektowa | http://localhost:8000 |
| Relacyjna | http://localhost:8001 |
| MongoDB | http://localhost:8002 |

Identyfikatory są lokalne dla danej bazy. Identyfikator z jednej bazy nie musi wskazywać tego samego rekordu w innej. Formularze i dane szczegółowe należy odświeżyć przy zmianie bazy.

Proponowany endpoint GET /api/v1/info pozwoli rozpoznać serwis.

```json
{
  "database": "mongodb",
  "apiVersion": "v1"
}
```

Wartości database proponujemy jako relational, object-relational oraz mongodb. Wspólny format nie wymaga jednakowej technologii ani jednakowych nazw wewnętrznych tabel i kolekcji.

## Konwencje HTTP i JSON

- Wszystkie ścieżki zaczynają się od /api/v1. Zasoby są nazwane po angielsku w liczbie mnogiej.
- Żądania i odpowiedzi z treścią używają application/json i UTF-8.
- Nazwy pól w JSON używają camelCase. Identyfikatory są nieprzezroczystymi łańcuchami, np. "42" albo "65a000000000000000000001". Klient nie interpretuje ich formatu.
- Daty bez czasu mają format YYYY-MM-DD. Daty z godziną mają format ISO 8601 ze strefą, np. 2026-03-01T18:00:00Z.
- Kwoty są łańcuchami dziesiętnymi z kropką, np. "120000.00", a walutę określa osobne pole currency. Dzięki temu nie tracimy precyzji. Proponowane zasady walut i precyzji opisano w sekcji propozycji do decyzji.
- Pola opcjonalne mogą mieć wartość null tam, gdzie wskazuje opis. Pusta lista ma wartość []. Pola w odpowiedziach występują także wtedy, gdy ich wartością jest null.
- PUT zastępuje cały obiekt wejściowy dla danego zasobu. Odpowiedź może zawierać dodatkowe pola wyliczone i powiązane dane, których nie przesyła się przy zapisie.
- Operacje zapisu wymagają roli administratora, a odczyt zalogowanego użytkownika. To propozycja do potwierdzenia przez zespół.

## Odpowiedzi i błędy

| Kod | Znaczenie |
| --- | --- |
| 200 | Odczyt lub edycja zakończona powodzeniem |
| 201 | Utworzono zasób. Nagłówek Location wskazuje jego adres, a treść zawiera utworzony zasób |
| 204 | Usunięto zasób. Odpowiedź nie zawiera treści |
| 400 | Nieprawidłowe dane lub parametry |
| 401 | Brak ważnego uwierzytelnienia |
| 403 | Użytkownik nie ma wymaganych uprawnień |
| 404 | Zasób lub endpoint nie istnieje w wybranej bazie |
| 409 | Konflikt, np. zajęty unikalny kod lub istniejące powiązania |
| 500 | Nieoczekiwany błąd serwera |
| 503 | Baza lub wymagana usługa jest niedostępna |

Przykładowy błąd walidacji przy statusie 400

```json
{
  "code": "validation_error",
  "message": "Sprawdź wprowadzone dane.",
  "errors": {
    "name": ["Nazwa jest wymagana."]
  }
}
```

Przy błędzie niezwiązanym z konkretnym polem errors jest pustym obiektem. Komunikat ma być zrozumiały dla użytkownika i nie zawierać szczegółów technicznych ani danych połączenia. Kody błędów są stabilnymi identyfikatorami, a treść message można zmieniać.

## Listy, wyszukiwanie i filtrowanie

Listy przyjmują page, pageSize, search, sort i direction, o ile dana operacja opisuje te parametry. page zaczyna się od 1, domyślne pageSize wynosi 20, a maksymalne 100. direction przyjmuje asc albo desc. Niedozwolone wartości zwracają 400. Dozwolone pola sortowania i wyszukiwania należy określić dla każdej listy. Domyślne sortowanie zawiera identyfikator jako dodatkowy klucz, dzięki czemu kolejność jest jednoznaczna.

Przykład GET /api/v1/teams?search=Warszawa&page=1&pageSize=20&sort=name&direction=asc

```json
{
  "items": [
    {
      "id": "65a000000000000000000001",
      "name": "Przykładowa Warszawa",
      "city": "Warszawa",
      "foundedYear": 1920,
      "countryId": "65a000000000000000000002",
      "homeStadiumId": "65a000000000000000000003"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "total": 1
}
```

total to liczba wyników po zastosowaniu filtrów, przed stronicowaniem. Pusta lista zwraca items: [] i total: 0. Przy zmianach danych między żądaniami wyniki kolejnych stron mogą się zmienić.

## Podstawowe zasoby

Dla zasobów poniżej proponujemy zestaw operacji GET i POST na kolekcji oraz GET, PUT i DELETE na /{id}. Proponowane pola, filtry i reguły usuwania znajdują się w sekcji propozycji do decyzji. Zapis powiązania do nieistniejącego rekordu zwraca 400, a usunięcie rekordu używanego przez inne dane zwraca 409, chyba że wspólnie ustalimy inną regułę.

| Zasób | Ścieżka | Przykładowe pola danych wejściowych |
| --- | --- | --- |
| Kraje | /api/v1/countries | name, isoCode |
| Rozgrywki | /api/v1/competitions | name, countryId, tier |
| Sezony | /api/v1/seasons | name, startDate, endDate |
| Edycje lig | /api/v1/leagues | competitionId, seasonId, name |
| Stadiony | /api/v1/stadiums | name, city, capacity, countryId |
| Drużyny | /api/v1/teams | name, city, foundedYear, countryId, homeStadiumId |
| Zawodnicy | /api/v1/players | firstName, lastName, birthDate, countryId |
| Trenerzy | /api/v1/coaches | firstName, lastName, birthDate, countryId |
| Sędziowie | /api/v1/referees | firstName, lastName, countryId |

Rozgrywki oznaczają np. Ekstraklasę jako cykl. Liga oznacza jej edycję w konkretnym sezonie. Jedna para competitionId i seasonId odpowiada jednej edycji. Propozycje pól i walidacji znajdują się w sekcji propozycji do decyzji.

Przykład POST /api/v1/teams

```json
{
  "name": "Przykładowa Warszawa",
  "city": "Warszawa",
  "foundedYear": 1920,
  "countryId": "65a000000000000000000002",
  "homeStadiumId": "65a000000000000000000003"
}
```

Odpowiedź 201 ma te same pola oraz id, jak w przykładzie listy. Identyfikator stadionu może mieć wartość null.

## Ligi i terminarz

| Operacja | Proponowany endpoint |
| --- | --- |
| Lista drużyn w edycji ligi | GET /api/v1/leagues/{leagueId}/teams |
| Dodanie drużyny do edycji | POST /api/v1/leagues/{leagueId}/teams |
| Usunięcie drużyny z edycji | DELETE /api/v1/leagues/{leagueId}/teams/{teamId} |
| Lista i utworzenie kolejek | GET, POST /api/v1/leagues/{leagueId}/rounds |
| Szczegóły, edycja i usunięcie kolejki | GET, PUT, DELETE /api/v1/leagues/{leagueId}/rounds/{roundId} |
| Tabela ligowa | GET /api/v1/leagues/{leagueId}/standings |
| Klasyfikacja strzelców | GET /api/v1/leagues/{leagueId}/top-scorers |

Dodanie drużyny przyjmuje {"teamId":"..."}. Kolejka w żądaniu ma pole number. Numer kolejki jest unikalny w edycji ligi. Usunięcie uczestnika lub kolejki powiązanych z meczami zwraca 409. Tabela i klasyfikacja opierają się na zakończonych meczach.

Przykładowa odpowiedź tabeli

```json
{
  "items": [
    {
      "position": 1,
      "teamId": "65a000000000000000000001",
      "teamName": "Przykładowa Warszawa",
      "played": 2,
      "won": 1,
      "drawn": 1,
      "lost": 0,
      "goalsFor": 3,
      "goalsAgainst": 1,
      "goalDifference": 2,
      "points": 4
    }
  ]
}
```

Proponowane zasady punktacji i kolejności znajdują się w sekcji propozycji do decyzji.

## Zawodnicy i historie

| Operacja | Proponowany endpoint |
| --- | --- |
| Lista i utworzenie kontraktów | GET, POST /api/v1/players/{playerId}/contracts |
| Szczegóły, edycja i usunięcie kontraktu | GET, PUT, DELETE /api/v1/players/{playerId}/contracts/{contractId} |
| Lista i utworzenie transferów | GET, POST /api/v1/players/{playerId}/transfers |
| Szczegóły, edycja i usunięcie transferu | GET, PUT, DELETE /api/v1/players/{playerId}/transfers/{transferId} |
| Lista i utworzenie kontuzji | GET, POST /api/v1/players/{playerId}/injuries |
| Szczegóły, edycja i usunięcie kontuzji | GET, PUT, DELETE /api/v1/players/{playerId}/injuries/{injuryId} |
| Statystyki zawodnika | GET /api/v1/players/{playerId}/statistics?leagueId={leagueId}&teamId={teamId} |
| Historia zatrudnienia trenera | GET, POST /api/v1/coaches/{coachId}/employments |
| Edycja lub usunięcie zatrudnienia | PUT, DELETE /api/v1/coaches/{coachId}/employments/{employmentId} |

Statystyki obejmują występy, minuty, bramki, asysty, żółte i czerwone kartki. Są wyliczane z zakończonych meczów. Kontrakty jednego zawodnika nie mogą mieć nakładających się okresów, a drużyny źródłowa i docelowa transferu muszą być różne. Proponowane pola i granice okresów opisano w sekcji propozycji do decyzji.

## Mecze i zdarzenia

| Operacja | Proponowany endpoint |
| --- | --- |
| Lista i utworzenie meczów | GET, POST /api/v1/matches |
| Szczegóły, edycja i usunięcie meczu | GET, PUT, DELETE /api/v1/matches/{matchId} |
| Odczyt lub zastąpienie składu | GET, PUT /api/v1/matches/{matchId}/lineup |
| Lista i utworzenie zmian | GET, POST /api/v1/matches/{matchId}/substitutions |
| Edycja lub usunięcie zmiany | PUT, DELETE /api/v1/matches/{matchId}/substitutions/{substitutionId} |
| Lista i utworzenie zdarzeń | GET, POST /api/v1/matches/{matchId}/events |
| Edycja lub usunięcie zdarzenia | PUT, DELETE /api/v1/matches/{matchId}/events/{eventId} |
| Odczyt lub zastąpienie czasów końca połów | GET, PUT /api/v1/matches/{matchId}/period-ends |

Listę meczów można filtrować m.in. przez leagueId, roundId, teamId i status. Gospodarz i gość muszą być różnymi uczestnikami edycji ligi. Mecz ma wielu sędziów. Wynik wynika z zapisanych bramek i nie jest edytowany osobnym polem przez klienta.

Przykładowe żądanie POST /api/v1/matches/{matchId}/events

```json
{
  "type": "goal",
  "teamId": "65a000000000000000000001",
  "playerId": "65a000000000000000000004",
  "assistPlayerId": null,
  "period": 1,
  "time": { "minute": 45, "added": 2 },
  "sequence": 1,
  "description": ""
}
```

Proponowane type to goal, penalty_goal, own_goal, yellow_card i red_card. Dla samobójczej bramki teamId oznacza drużynę zawodnika, a bramkę zalicza się przeciwnikowi. Zawodnik zdarzenia musi należeć do drużyny grającej w meczu. Do naliczania minut potrzebne są skład, zmiany, wykluczenia i czasy zakończenia połów. Proponowane zasady czasu i zakres meczów znajdują się w sekcji propozycji do decyzji.

## Uwierzytelnianie i użytkownicy

Konta są wspólne dla całej aplikacji. Zmiana wybranej bazy rozgrywek nie zmienia konta użytkownika. Proponowane operacje wspólnej usługi to POST /api/v1/auth/login, POST /api/v1/auth/logout, GET /api/v1/auth/me oraz administracyjne /api/v1/users.

Proponowany sposób logowania, przechowywania kont i weryfikacji uprawnień znajduje się w sekcji propozycji do decyzji. Ścieżki nie są jeszcze zaimplementowane.

## Stan obecnych implementacji

| Obszar | Python i PostgreSQL relacyjno-obiektowy | .NET i PostgreSQL relacyjny | .NET i MongoDB |
| --- | --- | --- | --- |
| Kontrakt v1 z tego dokumentu | Niezaimplementowany | Implementacja w `relational/` | Wstępna implementacja, z ograniczeniami opisanymi w `nosql/README.md` |
| Istniejące API | /zawodnicy, /mecze, /tabela i /strzelcy | /api/v1/... | /api/v1/... oraz wcześniejsze /api/countries, /api/games i pozostałe podstawowe zasoby |
| Identyfikatory | Liczby | Tekst w API v1 | Tekst w API v1, MongoDB Extended JSON we wcześniejszym API |
| Konta i autoryzacja | Brak w obecnym API | Brak wspólnej usługi kont | Brak w obecnym API |

Istniejące API w Pythonie umożliwia ręczne ustawienie wyniku. Propozycja v1 wylicza wynik ze zdarzeń i wymaga uzgodnienia oraz dostosowania implementacji. MongoDB ma wstępne API v1. Jego zgodność z pozostałymi backendami i pełne połączenie z frontendem wymagają dalszych testów.

## Propozycje do decyzji zespołu

Wszystkie poniższe punkty są propozycją do zaakceptowania lub zmiany. Nie opisują obecnych możliwości backendów.

### 1. Adresy i nazwy

Przyjmujemy angielskie nazwy zasobów, camelCase w JSON i prefiks /api/v1. Trzy backendy działają niezależnie. Adresy z tabeli na początku dokumentu służą do lokalnych testów poszczególnych serwisów.

W aplikacji przeglądarkowej proponujemy jeden adres publiczny i bramkę, która kieruje żądania do wybranego backendu. Ścieżka `/db/mongodb/api/v1/teams` trafia do ścieżki `/api/v1/teams` serwisu MongoDB, a identyczne reguły dotyczą pozostałych baz. Logowanie działa pod `/api/v1/auth/...` na tym samym adresie publicznym. Przełącznik wybiera segment ścieżki w kolejnych żądaniach. Każda operacja odczytuje i zapisuje wyłącznie wskazaną bazę. Usługa kont jest wspólna.

### 2. Pola i reguły zasobów

W żądaniach POST i PUT podajemy wszystkie wymienione pola. Wartość null jest dozwolona tylko tam, gdzie wskazano. Każda odpowiedź pojedynczego zasobu zawiera dodatkowo id. Nazwy i opisy obcinamy z białych znaków na początku i końcu. Nazwy nie mogą być puste.

| Zasób | Proponowane pola i ograniczenia |
| --- | --- |
| Kraj | name, isoCode. Kod dwuliterowy ISO 3166-1 alpha-2 pisany wielkimi literami, unikalny w bazie |
| Rozgrywki | name, countryId, tier. tier jest dodatnią liczbą całkowitą |
| Sezon | name, startDate, endDate. Koniec nie jest wcześniejszy niż początek |
| Edycja ligi | competitionId, seasonId, name. Para competitionId i seasonId jest unikalna. Nazwa sezonu w ramach tych samych rozgrywek jest unikalna |
| Stadion | name, city, countryId, capacity. capacity jest dodatnią liczbą całkowitą albo null |
| Drużyna | name, city, foundedYear, countryId, homeStadiumId. Rok założenia od 1800 do bieżącego roku, stadion może być null |
| Zawodnik | firstName, lastName, birthDate, countryId. Data urodzenia nie jest przyszła |
| Trener | firstName, lastName, birthDate, countryId. Data urodzenia nie jest przyszła |
| Sędzia | firstName, lastName, countryId |
| Mecz | leagueId, roundId, stadiumId, hostTeamId, guestTeamId, refereeIds, gameDate, status. refereeIds jest tablicą i może być pusta przed wyznaczeniem sędziów. Wynik jest polem wyłącznie do odczytu |
| Kolejka | number. Dodatnia liczba całkowita, unikalna w edycji ligi |
| Kontrakt | teamId, position, startDate, endDate, shirtNumber, salary, currency. endDate i shirtNumber mogą być null. salary i currency są albo obie null, albo obie podane. Numer koszulki od 1 do 99 |
| Transfer | fromTeamId, toTeamId, transferDate, amount, currency. Drużyny muszą być różne. amount i currency są albo obie null, albo obie podane |
| Kontuzja | type, startDate, endDate, description. endDate może być null, description może być puste |
| Zatrudnienie | teamId, startDate, endDate, role. endDate może być null, role ma wartości head_coach, assistant_coach lub other |

Pozycje proponujemy jako goalkeeper, defender, midfielder, forward lub other. Typy kontuzji jako fracture, strain, sprain lub other. Opis pozwala doprecyzować typ other. Kontrakt obowiązuje od startDate do endDate włącznie, a null oznacza brak ustalonego końca. Dwa kontrakty tego samego zawodnika nie mogą obejmować wspólnego dnia.

Każdy rekord powiązany z innymi danymi jest chroniony przed usunięciem przez odpowiedź 409. Przykładowo kraj używany przez drużynę, zawodnik ze zdarzeniem i kolejka z meczem nie mogą zostać usunięte, dopóki powiązania istnieją. Usuwanie meczu wymaga uprzedniego usunięcia jego składu, zmian i zdarzeń. Ta reguła chroni dane także wtedy, gdy implementacje przechowują je jako dokumenty zagnieżdżone.

### 3. Dostęp i role

Przyjmujemy role user i admin. Każdy odczyt danych rozgrywek wymaga zalogowania. user może przeglądać, wyszukiwać, filtrować i sortować. admin ma dodatkowo prawo tworzenia, edycji i usuwania danych oraz zarządzania kontami i rolami. Lista użytkowników i zmiana cudzych kont są dostępne wyłącznie administratorowi. Konto startowe administratora jest tworzone podczas konfiguracji środowiska, bez domyślnego hasła zapisanego w repozytorium.

### 4. Wspólne konta i sesja

Proponujemy niezależną usługę kont z osobną bazą PostgreSQL przeznaczoną na konta i sesje. Jest to wspólna baza techniczna dla kont, niezależna od trzech baz rozgrywek. Dzięki temu wybór bazy rozgrywek nie zmienia konta, a niedostępność jednej bazy rozgrywek nie blokuje logowania.

- Login i e-mail są unikalne bez rozróżniania wielkości liter po usunięciu białych znaków z początku i końca. Użytkownik loguje się loginem i hasłem.
- Hasła przechowujemy jako skróty Argon2id z unikalną solą, zgodnie z [zaleceniami OWASP](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html). Hasła i identyfikatory sesji nie trafiają do logów.
- Przeglądarka korzysta z nieprzezroczystego identyfikatora sesji w ciasteczku HttpOnly, Secure i SameSite=Lax. W środowisku wymagającym HTTPS konfigurujemy lokalny HTTPS. Stosujemy ochronę CSRF dla operacji zmieniających stan i weryfikację Origin. SameSite stanowi dodatkową ochronę, zgodnie z [OWASP](https://cheatsheetseries.owasp.org/cheatsheets/Session_Management_Cheat_Sheet.html).
- Bramkę umieszczamy na tym samym adresie co frontend. Przekazuje ciasteczko do usługi kont w celu sprawdzenia sesji i roli przy każdym żądaniu oraz kieruje do wybranego backendu. Backend przyjmuje tożsamość wyłącznie od zaufanej bramki, przez wewnętrzną sieć, po usunięciu takich nagłówków z żądania klienta. Weryfikacja uprawnień jest wymagana dla każdej operacji.
- POST /api/v1/auth/login przyjmuje login i password. GET /api/v1/auth/me zwraca id, login, email, role. POST /api/v1/auth/logout unieważnia sesję. Sesja wygasa po 30 minutach bezczynności i najpóźniej po 12 godzinach. Zmiana roli lub blokada konta jest widoczna przy następnym sprawdzeniu sesji. Stosujemy ograniczenie prób logowania.
- Awaria usługi kont blokuje operacje wymagające uwierzytelnienia i skutkuje odpowiedzią 503. Nie uznajemy niedostępności za przyznanie dostępu.

### 5. Mecze, czas i tabela

Obsługujemy mecze ligowe składające się z dwóch połów. Dogrywka i rzuty karne nie są częścią pierwszej wersji. Statusy meczu przyjmują scheduled, in_progress, finished albo cancelled.

Czas zawiera period, minute i added. Pierwsza połowa używa minut 0–45, druga 46–90. added jest nieujemne i może być dodatnie wyłącznie przy 45 w pierwszej albo 90 w drugiej połowie. W związku z tym 45+1 i 46 to różne chwile. Koniec połowy zapisujemy jako 45 plus jej rzeczywisty czas doliczony oraz 90 plus czas doliczony drugiej połowy. Wydarzenia w danej połowie nie mogą wypadać po zapisanym końcu tej połowy.

Do obliczeń czas gry jest osią ciągłą bez przerwy między połowami. Druga połowa zaczyna się po rzeczywistym końcu pierwszej. 46. minuta oznacza jedną minutę od rozpoczęcia drugiej połowy. Długość występu liczymy jako różnicę czasów wejścia i zejścia, wykluczenia albo końca meczu. Ponieważ zapis ma dokładność do minuty, wynik jest przybliżony do pełnych minut. Gracz pierwszego składu ma wejście w czasie 0. Występ rezerwowego liczymy po wejściu. Przy zdarzeniach w tej samej minucie proponujemy jawne pole sequence jako dodatnią liczbę całkowitą, unikalną w danym meczu, które określa ich kolejność. Te zasady wymagają wspólnej implementacji.

Tabela przyznaje 3 punkty za wygraną, 1 za remis i 0 za porażkę. Sortowanie to kolejno punkty, bilans bramek i zdobyte bramki malejąco, następnie nazwa drużyny i id rosnąco. Drużyny o tym samym dorobku sportowym zajmują tę samą pozycję, a nazwa i id jedynie stabilizują wyświetlanie. Uwzględniamy wszystkie zapisane drużyny ligi, także bez meczów.

### 6. Listy i ekrany

Proponowany pierwszy zakres ekranu listy obejmuje nazwę, podstawowe dane rekordu, wyszukiwanie i stronicowanie. Ekran szczegółów pokazuje dane oraz powiązania. Formularz edycji pobiera najpierw aktualną wersję danych.

| Lista | search | Filtry | sort |
| --- | --- | --- | --- |
| Kraje | name, isoCode | brak | name |
| Rozgrywki | name | countryId | name, tier |
| Sezony | name | brak | name, startDate |
| Ligi | name | competitionId, seasonId | name |
| Stadiony | name, city | countryId | name, city, capacity |
| Drużyny | name, city | countryId, leagueId | name, city, foundedYear |
| Zawodnicy i trenerzy | firstName, lastName | countryId, teamId | lastName, firstName |
| Sędziowie | firstName, lastName | countryId | lastName, firstName |
| Mecze | brak | leagueId, roundId, teamId, status | gameDate |

search wyszukuje fragment tekstu bez rozróżniania wielkości liter. Pola sortowania są dozwolone tylko zgodnie z tabelą, a domyślne sortowanie przyjmuje pierwsze pole z kolumny sort rosnąco. Backend dodaje id jako ostatni klucz. Obsługę znaków diakrytycznych utrzymujemy zgodną między bazami i ustalimy w testach zgodności.

### 7. Waluty i precyzja

Kwota transferu amount to łączna wartość transferu, a salary to miesięczne wynagrodzenie brutto. Obydwie kwoty są nieujemnymi łańcuchami dziesiętnymi z dokładnie dwoma cyframi po kropce, najwyżej dziesięcioma cyframi przed kropką. currency zawiera trzyliterowy kod ISO 4217. Proponujemy na start waluty PLN i EUR, bez automatycznego przeliczania. null oznacza wartość nieznaną, zaś `"0.00"` oznacza zerową kwotę. Ograniczenia identycznie stosują wszystkie backendy.

Po akceptacji należy przygotować szczegółowe definicje operacji i maszynową specyfikację OpenAPI. Testy zgodności powinny sprawdzać ten sam kontrakt na wszystkich implementacjach.
