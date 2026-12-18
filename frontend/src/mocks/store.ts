import type { Entity, LineupItem, PeriodEnd } from '../api/types';

/**
 * Magazyn danych jednej bazy w pamięci przeglądarki. Każda baza ma własny magazyn i własny
 * format identyfikatorów, tak jak niezależne serwisy z kontraktu.
 */
export class MockStore {
  readonly collections = new Map<string, Entity[]>();
  /** Kolekcje zagnieżdżone: klucz to ścieżka rodzica i nazwa, np. "players/1/contracts". */
  readonly nested = new Map<string, Entity[]>();
  readonly leagueTeams = new Map<string, string[]>();
  readonly lineups = new Map<string, LineupItem[]>();
  readonly periodEnds = new Map<string, PeriodEnd[]>();
  private counter = 0;

  constructor(private readonly objectIds: boolean) {}

  nextId(): string {
    this.counter += 1;
    return this.objectIds ? `65a${this.counter.toString(16).padStart(21, '0')}` : String(this.counter);
  }

  list(name: string): Entity[] {
    if (!this.collections.has(name)) this.collections.set(name, []);
    return this.collections.get(name)!;
  }

  children(key: string): Entity[] {
    if (!this.nested.has(key)) this.nested.set(key, []);
    return this.nested.get(key)!;
  }

  insert(name: string, record: Omit<Entity, 'id'>): Entity {
    const entity = { ...record, id: this.nextId() } as Entity;
    this.list(name).push(entity);
    return entity;
  }

  insertChild(key: string, record: Omit<Entity, 'id'>): Entity {
    const entity = { ...record, id: this.nextId() } as Entity;
    this.children(key).push(entity);
    return entity;
  }
}

type Variant = 'object-relational' | 'mongodb' | 'other';

/** Dane przykładowe. Bazy różnią się zawartością, żeby było widać, że przełącznik zmienia źródło danych. */
export function seedStore(store: MockStore, variant: Variant): void {
  const pl = store.insert('countries', { name: 'Polska', isoCode: 'PL' });
  store.insert('countries', { name: 'Hiszpania', isoCode: 'ES' });
  const competition = store.insert('competitions', { name: 'Ekstraklasa', countryId: pl.id, tier: 1 });
  const season = store.insert('seasons', { name: '2026/2027', startDate: '2026-07-17', endDate: '2027-05-30' });
  const league = store.insert('leagues', { competitionId: competition.id, seasonId: season.id, name: 'Ekstraklasa 2026/2027' });
  const round = store.insertChild(`leagues/${league.id}/rounds`, { leagueId: league.id, number: 1 });

  const clubs =
    variant === 'mongodb'
      ? [
          ['Lech Poznań', 'Poznań', 1922, 'Stadion Poznań', 41000],
          ['Raków Częstochowa', 'Częstochowa', 1921, 'Stadion Miejski Raków', 5500],
          ['Pogoń Szczecin', 'Szczecin', 1948, 'Stadion Floriana Krygiera', 21000],
        ]
      : [
          ['Legia Warszawa', 'Warszawa', 1916, 'Stadion Wojska Polskiego', 31000],
          ['Jagiellonia Białystok', 'Białystok', 1920, 'Stadion Miejski', 22000],
          ['Wisła Kraków', 'Kraków', 1906, 'Stadion Miejski im. H. Reymana', 33000],
        ];
  const teams = clubs.map(([name, city, foundedYear, stadiumName, capacity]) => {
    const stadium = store.insert('stadiums', { name: stadiumName, city, capacity, countryId: pl.id });
    return store.insert('teams', { name, city, foundedYear, countryId: pl.id, homeStadiumId: stadium.id });
  });
  store.leagueTeams.set(league.id, teams.map((t) => t.id));

  const people = [
    ['Adam', variant === 'mongodb' ? 'Lis' : 'Mazur', 0],
    ['Piotr', variant === 'mongodb' ? 'Wrona' : 'Sowa', 0],
    ['Kamil', variant === 'mongodb' ? 'Dudek' : 'Kruk', 1],
    ['Marek', variant === 'mongodb' ? 'Gil' : 'Czajka', 1],
  ] as const;
  const players = people.map(([firstName, lastName, teamIndex]) => {
    const player = store.insert('players', { firstName, lastName, birthDate: '2000-05-10', countryId: pl.id });
    store.insertChild(`players/${player.id}/contracts`, {
      playerId: player.id, teamId: teams[teamIndex]!.id, position: 'forward', startDate: '2025-07-01',
      endDate: null, shirtNumber: 9, salary: '25000.00', currency: 'PLN',
    });
    return player;
  });
  const coach = store.insert('coaches', { firstName: 'Jan', lastName: 'Trener', birthDate: '1975-03-01', countryId: pl.id });
  store.insertChild(`coaches/${coach.id}/employments`, {
    coachId: coach.id, teamId: teams[0]!.id, startDate: '2024-07-01', endDate: null, role: 'head_coach',
  });
  const referee = store.insert('referees', { firstName: 'Szymon', lastName: 'Sędzia', countryId: pl.id });

  const [host, guest] = [teams[0]!, teams[1]!];
  const match = store.insert('matches', {
    leagueId: league.id, roundId: round.id, stadiumId: host.homeStadiumId, hostTeamId: host.id,
    guestTeamId: guest.id, refereeIds: [referee.id], gameDate: '2026-07-18T18:00:00Z', status: 'finished',
  });
  store.insert('matches', {
    leagueId: league.id, roundId: round.id, stadiumId: teams[2]!.homeStadiumId, hostTeamId: teams[2]!.id,
    guestTeamId: host.id, refereeIds: [], gameDate: '2026-12-20T17:00:00Z', status: 'scheduled',
  });
  store.lineups.set(match.id, players.map((p, i) => ({ teamId: i < 2 ? host.id : guest.id, playerId: p.id, starting: true })));
  store.periodEnds.set(match.id, [
    { period: 1, time: { minute: 45, added: 1 } },
    { period: 2, time: { minute: 90, added: 3 } },
  ]);
  store.insertChild(`matches/${match.id}/events`, {
    matchId: match.id, type: 'goal', teamId: host.id, playerId: players[0]!.id, assistPlayerId: players[1]!.id,
    period: 1, time: { minute: 23, added: 0 }, sequence: 1, description: '',
  });
}
