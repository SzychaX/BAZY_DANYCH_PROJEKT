# MongoDB dla rozgrywek piłkarskich

Inicjalizator .NET 10 tworzy 10 kolekcji bez danych. Polecenia wykonaj z katalogu repozytorium.

```powershell
dotnet run --project nosql -- --preview
docker compose -f nosql/compose.yaml up -d --wait
dotnet run --project nosql
```

Pierwsze polecenie tylko wypisuje walidatory. Drugie uruchamia lokalny serwer bez uwierzytelniania i można je pominąć przy własnym MongoDB. Ostatnie stosuje schemat i indeksy. Domyślne wartości zmiennych środowiskowych to MONGODB_URI=mongodb://127.0.0.1:27017 oraz MONGODB_DATABASE=football. Użyj dedykowanej bazy. Ponowne uruchomienie zastępuje walidatory istniejących kolekcji bez usuwania dokumentów. Nie sprawdza wstecznie istniejących danych. Duplikaty mogą uniemożliwić utworzenie indeksu unikalnego.

## Zasady zapisu

- Wszystkie pola są wymagane. Puste historie zapisuj jako [], a nieznany koniec okresu jako date_to równe null.
- Dokumenty główne mają _id, elementy tablic mają id. Wszystkie te identyfikatory są typu ObjectId. Kwoty transferów są typu Decimal128 w euro.
- games oznacza rozgrywki. W leagues para id_game i id_season jest unikalna. Numer i id kolejki są unikalne w obrębie ligi.
- matches.result zawiera host_score i guest_score. Przed pierwszym gwizdkiem wpisz 0 i 0. Status określa etap meczu.
- Walidatory sprawdzają typ referencji. Sprawdzenie istnienia dokumentu, przynależności kolejki do ligi i poprawności kodów słownikowych pozostaje po stronie przyszłego backendu.

## Rozszerzony model meczu

- leagues.teams zawiera identyfikatory uczestników edycji ligi. Drużyna ma city i founded_year, a kontrakt salary typu Decimal128.
- matches.referees to lista identyfikatorów sędziów. lineup zapisuje drużynę, zawodnika i informację starting. substitutions zawiera drużynę, zawodników schodzącego i wchodzącego, numer połowy i czas.
- period_ends przechowuje numer połowy i czas jej zakończenia. Czas ma pola minute oraz added, np. 45 i 2 oznacza 45+2. Planowane mecze mogą mieć puste tablice.
- incident przechowuje rodzaj zdarzenia (gol, karny, samobój, żółta, czerwona), drużynę zawodnika, zawodnika, opcjonalną asystę jako id_assist lub null, połowę, czas i opis. Przy samobóju id_team wskazuje drużynę zawodnika, a bramkę zalicza się przeciwnikowi.
- result pozostaje zapisanym polem. Przyszły backend musi przeliczać je ze zdarzeń i aktualizować razem z nimi. Statystyki będą wyliczane z zakończonych meczów. Nie są jeszcze zaimplementowane.
- Przynależność drużyn i zawodników, poprawność składów, zmian, okresów kontraktów, kolejność zdarzeń, wynik oraz reguły liczenia czasu wymagają implementacji w backendzie. Walidator nie egzekwuje tych reguł.
- Przyjęto na razie model dwóch połów. Obsługa dogrywki i rzutów karnych wymaga dalszych ustaleń.

Bieżące walidatory można wyświetlić poleceniem --preview.