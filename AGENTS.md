# Wskazówki dla asystentów pracujących nad projektem

## Cel projektu

Aplikacja zarządza rozgrywkami piłkarskimi i docelowo obsługuje trzy niezależne bazy: relacyjną, relacyjno-obiektową oraz NoSQL. Użytkownik może zmieniać aktywną bazę bez restartu aplikacji. Odczyty i zapisy dotyczą wyłącznie wybranej bazy. Dane nie są synchronizowane między bazami. Identyfikatory są lokalne dla danej bazy.

Każdy programista może wybrać język i technologie dla swojego backendu. Wszystkie implementacje mają docelowo zapewniać zgodne funkcjonalności i wspólny sposób współpracy z frontendem. Konta użytkowników mają być wspólne dla całej aplikacji.

## Orientacja w repozytorium

- `app/` i `db/` zawierają istniejącą implementację FastAPI oraz relacyjno-obiektowy schemat PostgreSQL.
- `nosql/` zawiera implementację MongoDB w C# i .NET 10. Szczegóły uruchomienia i stan funkcji opisuje `nosql/README.md`.
- `docs/api-contract.md` zawiera propozycję wspólnego API. Sprawdź aktualny status dokumentu przed jego wykorzystaniem.
- Główny `docker-compose.yml` dotyczy istniejącego projektu PostgreSQL. MongoDB ma osobny `nosql/compose.yaml`.

## Zakres zmian i współpraca

- Zacznij od przeczytania odpowiedniego kodu i dokumentacji. Sprawdź stan repozytorium i zachowaj istniejące zmiany innych osób.
- Pracuj w zakresie zadania. Nie przebudowuj ani nie przenoś cudzych implementacji bez potrzeby wynikającej z zadania. W razie koniecznej zmiany współdzielonego elementu opisz jej wpływ.
- Traktuj uzgodnione wymagania i bezpośrednie instrukcje użytkownika jako nadrzędne wobec tego pliku. Aktualizuj ten dokument, gdy zespół uzgodni nowe zasady.
- Komunikuj się z użytkownikiem po polsku, chyba że poprosi inaczej. Zachowuj istniejący styl i konwencje danej części projektu.

## API i zasady biznesowe

- Przed zmianą endpointów sprawdź `docs/api-contract.md` oraz aktualną implementację. Dokument może zawierać propozycje, które nie zostały jeszcze zaakceptowane ani wdrożone. Nie przedstawiaj ich jako gotowych funkcji czy ustalonych decyzji.
- Podczas implementacji uzgodnionego wspólnego kontraktu zachowuj zgodność operacji, formatów i reguł biznesowych między backendami. Różnice wynikające ze stanu prac lub ograniczeń opisz w odpowiedzi i dokumentacji.
- Wspólny format API nie wymaga identycznych wewnętrznych modeli baz. Unikaj ujawniania szczegółów konkretnej bazy w nowym, uzgodnionym kontrakcie.
- Waliduj dane wejściowe w backendzie, sprawdzaj powiązania i obsługuj błędy. Logi i odpowiedzi nie powinny ujawniać haseł, tokenów ani danych połączenia.
- Wyniki i statystyki mają docelowo wynikać z danych meczu. Przy obsłudze czasu zachowuj rozróżnienie minuty podstawowej i doliczonej, np. 45+1 oraz 46. Szczegółowe zasady w roboczym kontrakcie wymagają akceptacji zespołu.

## Organizacja kodu

- Rozdzielaj obsługę HTTP, reguły aplikacji i dostęp do danych w sposób odpowiedni dla języka i wielkości zmiany. Unikaj koncentrowania nowych funkcji w jednym dużym pliku.
- Stosuj konwencje nazewnictwa i formatowania używane w danej implementacji. Dla nowych elementów preferuj czytelne angielskie nazwy techniczne, chyba że istniejący kod lub uzgodniony kontrakt wskazuje inaczej.
- Nie zapisuj sekretów ani rzeczywistych danych dostępowych w repozytorium. Konfigurację połączeń przekazuj przez konfigurację środowiska lub inne mechanizmy właściwe dla projektu.
- Aktualizuj dokumentację, jeśli zmieniają się sposób uruchomienia, konfiguracja lub publiczne zachowanie API. Oddzielaj opis istniejącego działania od propozycji.

## Weryfikacja

- Uruchamiaj kompilację i testy odpowiednie do zmiany. Dodawaj testy dla istotnych reguł biznesowych i przypadków błędnych. Podawaj ograniczenia weryfikacji, jeśli czegoś nie udało się sprawdzić.
- Testy zapisujące dane uruchamiaj na wydzielonej bazie testowej. Przed zastosowaniem zmienionego schematu do istniejącej bazy sprawdź wpływ na dane. Nie usuwaj wolumenów ani danych użytkownika bez wyraźnego polecenia.
- Dla części MongoDB podstawowe polecenia to `dotnet build nosql`, `dotnet run --project nosql -- --preview` oraz polecenia uruchomienia opisane w `nosql/README.md`. `--init` zmienia walidatory i indeksy wskazanej bazy.
