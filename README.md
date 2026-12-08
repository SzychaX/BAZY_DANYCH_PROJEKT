# Rozgrywki piłkarskie – PostgreSQL (model relacyjno-obiektowy) + Docker

## Uruchomienie
    docker compose up --build

- API + Swagger: http://localhost:8000/docs
- PostgreSQL: localhost:5432, baza/użytkownik/hasło: `football`
- Konsola SQL: `docker compose exec db psql -U football -d football`
- Zapytania demo: `docker compose exec db psql -U football -d football -f /demo/demo_queries.sql`
- Reset bazy (ponowne wykonanie skryptów init): `docker compose down -v && docker compose up --build`

## Struktura
    docker-compose.yml
    db/init/01_schema.sql     typy COMPOSITE/ENUM, tabele, funkcje, widoki
    db/init/02_seed.sql       dane przykładowe
    db/demo_queries.sql       zapytania demonstrujące typy obiektowe
    app/                      FastAPI + psycopg 3
