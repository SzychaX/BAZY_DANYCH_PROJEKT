"""REST API do systemu zarządzania rozgrywkami piłkarskimi (PostgreSQL, model relacyjno-obiektowy).
Dokumentacja interaktywna: http://localhost:8000/docs
"""
import os
import psycopg
from psycopg import errors
from psycopg.rows import dict_row
from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field
from datetime import date

DSN = os.getenv("DATABASE_URL", "postgresql://football:football@localhost:5432/football")
app = FastAPI(title="Rozgrywki piłkarskie – relacyjno-obiektowa baza PostgreSQL")


def run(sql, params=None, one=False):
    """Wykonuje zapytanie; commit następuje przy wyjściu z bloku `with connect`."""
    try:
        with psycopg.connect(DSN, row_factory=dict_row) as conn:
            cur = conn.execute(sql, params)
            if cur.description is None:
                return None
            return cur.fetchone() if one else cur.fetchall()
    except (errors.CheckViolation, errors.ForeignKeyViolation,
            errors.InvalidTextRepresentation, errors.NotNullViolation) as e:
        raise HTTPException(status_code=400, detail=str(e).splitlines()[0])


# ---------- modele wejściowe ----------
class ZawodnikIn(BaseModel):
    imie: str
    nazwisko: str
    narodowosc: str
    data_urodzenia: date
    pozycja: str | None = None


class BramkaIn(BaseModel):
    id_zawodnika: int
    minuta: int = Field(ge=0, le=130)
    doliczony: int = Field(0, ge=0, le=30)
    typ: str = "gol"


class KartkaIn(BaseModel):
    id_zawodnika: int
    minuta: int = Field(ge=0, le=130)
    doliczony: int = Field(0, ge=0, le=30)
    kolor: str  # 'żółta' | 'czerwona' – walidacja po stronie ENUM w bazie


class WynikIn(BaseModel):
    gospodarze: int = Field(ge=0)
    goscie: int = Field(ge=0)
    status: str = "zakończony"


# ---------- zawodnicy (typ złożony dane_osobowe_t) ----------
@app.get("/zawodnicy")
def lista_zawodnikow():
    return run("""
        SELECT id_zawodnika, (dane).imie, (dane).nazwisko, (dane).narodowosc,
               data_urodzenia, pozycja
        FROM zawodnik ORDER BY id_zawodnika""")


@app.post("/zawodnicy", status_code=201)
def dodaj_zawodnika(z: ZawodnikIn):
    return run("""
        INSERT INTO zawodnik (dane, data_urodzenia, pozycja)
        VALUES (ROW(%s,%s,%s)::dane_osobowe_t, %s, %s)
        RETURNING id_zawodnika""",
        (z.imie, z.nazwisko, z.narodowosc, z.data_urodzenia, z.pozycja), one=True)


# ---------- mecze (wynik_meczu_t, status_meczu_t) ----------
@app.get("/mecze")
def lista_meczow():
    return run("""
        SELECT m.id_meczu, k.numer AS kolejka,
               d1.nazwa AS gospodarz, d2.nazwa AS gosc,
               wynik_tekst(m.wynik) AS wynik, m.status::text AS status
        FROM mecz m
        JOIN kolejka k  ON k.id_kolejki = m.id_kolejki
        JOIN druzyna d1 ON d1.id_druzyny = m.gospodarz_id
        JOIN druzyna d2 ON d2.id_druzyny = m.gosc_id
        ORDER BY k.numer, m.id_meczu""")


@app.get("/mecze/{id_meczu}")
def szczegoly_meczu(id_meczu: int):
    mecz = run("""
        SELECT m.id_meczu, d1.nazwa AS gospodarz, d2.nazwa AS gosc,
               (m.wynik).gospodarze, (m.wynik).goscie, m.status::text AS status
        FROM mecz m
        JOIN druzyna d1 ON d1.id_druzyny = m.gospodarz_id
        JOIN druzyna d2 ON d2.id_druzyny = m.gosc_id
        WHERE m.id_meczu = %s""", (id_meczu,), one=True)
    if not mecz:
        raise HTTPException(404, "Nie znaleziono meczu")
    mecz["bramki"] = run("""
        SELECT pelne_imie(z.dane) AS zawodnik, formatuj_czas(b.czas) AS minuta, b.typ
        FROM bramka b JOIN zawodnik z USING (id_zawodnika)
        WHERE b.id_meczu = %s ORDER BY (b.czas).minuta, (b.czas).doliczony""", (id_meczu,))
    mecz["kartki"] = run("""
        SELECT pelne_imie(z.dane) AS zawodnik, formatuj_czas(k.czas) AS minuta, k.kolor::text AS kolor
        FROM kartka k JOIN zawodnik z USING (id_zawodnika)
        WHERE k.id_meczu = %s ORDER BY (k.czas).minuta, (k.czas).doliczony""", (id_meczu,))
    return mecz


@app.put("/mecze/{id_meczu}/wynik")
def ustaw_wynik(id_meczu: int, w: WynikIn):
    r = run("""
        UPDATE mecz SET wynik = ROW(%s,%s)::wynik_meczu_t, status = %s::status_meczu_t
        WHERE id_meczu = %s RETURNING id_meczu, wynik_tekst(wynik) AS wynik, status::text AS status""",
        (w.gospodarze, w.goscie, w.status, id_meczu), one=True)
    if not r:
        raise HTTPException(404, "Nie znaleziono meczu")
    return r


@app.post("/mecze/{id_meczu}/bramki", status_code=201)
def dodaj_bramke(id_meczu: int, b: BramkaIn):
    return run("""
        INSERT INTO bramka (id_meczu, id_zawodnika, czas, typ)
        VALUES (%s, %s, ROW(%s,%s)::czas_meczowy_t, %s)
        RETURNING id_bramki, formatuj_czas(czas) AS minuta""",
        (id_meczu, b.id_zawodnika, b.minuta, b.doliczony, b.typ), one=True)


@app.post("/mecze/{id_meczu}/kartki", status_code=201)
def dodaj_kartke(id_meczu: int, k: KartkaIn):
    return run("""
        INSERT INTO kartka (id_meczu, id_zawodnika, czas, kolor)
        VALUES (%s, %s, ROW(%s,%s)::czas_meczowy_t, %s::kolor_kartki_t)
        RETURNING id_kartki, formatuj_czas(czas) AS minuta, kolor::text AS kolor""",
        (id_meczu, k.id_zawodnika, k.minuta, k.doliczony, k.kolor), one=True)


# ---------- statystyki (widoki) ----------
@app.get("/tabela/{id_sezonu}")
def tabela(id_sezonu: int):
    return run("""SELECT * FROM tabela_ligowa WHERE id_sezonu = %s
                  ORDER BY punkty DESC, bilans DESC, bramki_zdobyte DESC""", (id_sezonu,))


@app.get("/strzelcy/{id_sezonu}")
def strzelcy(id_sezonu: int):
    return run("""SELECT zawodnik, bramki FROM klasyfikacja_strzelcow
                  WHERE id_sezonu = %s ORDER BY bramki DESC, zawodnik""", (id_sezonu,))
