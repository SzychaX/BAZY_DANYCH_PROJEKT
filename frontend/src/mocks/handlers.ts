import { http, HttpResponse, passthrough } from 'msw';
import type { Entity, LineupItem, Match, PeriodEnd } from '../api/types';
import { MockStore, seedStore } from './store';

/**
 * Uproszczona implementacja kontraktu v1 w pamięci: listy ze stronicowaniem, wyszukiwaniem,
 * filtrami i sortowaniem, zasoby zagnieżdżone, skład, końce połów, tabela i strzelcy.
 * Waliduje tylko podstawowe reguły; pełną walidację zapewniają prawdziwe backendy.
 */

const searchFields = ['name', 'city', 'isoCode', 'firstName', 'lastName'];

/** Pola, przez które inne rekordy wskazują dany zasób (do odpowiedzi 409 przy usuwaniu). */
const referencingFields: Record<string, string[]> = {
  countries: ['countryId'],
  competitions: ['competitionId'],
  seasons: ['seasonId'],
  leagues: ['leagueId'],
  stadiums: ['homeStadiumId', 'stadiumId'],
  teams: ['teamId', 'hostTeamId', 'guestTeamId', 'fromTeamId', 'toTeamId'],
  players: ['playerId', 'assistPlayerId', 'playerInId', 'playerOutId'],
  referees: ['refereeIds'],
};

const error = (status: number, code: string, message: string, errors: Record<string, string[]> = {}) =>
  HttpResponse.json({ code, message, errors }, { status });
const notFound = () => error(404, 'not_found', 'Nie znaleziono zasobu w wybranej bazie.');

export function createStores(keys: string[]): Map<string, MockStore> {
  return new Map(
    keys.map((key) => {
      const store = new MockStore(key === 'mongodb');
      seedStore(store, key === 'mongodb' ? 'mongodb' : key === 'object-relational' ? 'object-relational' : 'other');
      return [key, store];
    }),
  );
}

export function createHandlers(stores: Map<string, MockStore>) {
  return [
    http.all('*/db/:db/api/v1/*', async ({ request, params }) => {
      const store = stores.get(String(params.db));
      if (!store) return passthrough();
      const url = new URL(request.url);
      const path = url.pathname.split('/api/v1/')[1] ?? '';
      const segments = path.split('/').filter(Boolean);
      const body = ['POST', 'PUT'].includes(request.method) ? ((await request.json().catch(() => null)) as Record<string, unknown> | null) : null;
      if (['POST', 'PUT'].includes(request.method) && (body === null || typeof body !== 'object')) {
        return error(400, 'validation_error', 'Nieprawidłowy format danych żądania.');
      }
      return route(store, String(params.db), request.method, segments, url.searchParams, body ?? {});
    }),
  ];
}

function route(store: MockStore, db: string, method: string, s: string[], query: URLSearchParams, body: Record<string, unknown>) {
  const [resource, id, sub, subId] = s;
  if (resource === 'info' && s.length === 1) return HttpResponse.json({ database: db, apiVersion: 'v1' });
  if (!resource || !store.collections.has(resource)) return error(404, 'not_found', 'Endpoint nie istnieje.');

  if (s.length === 1) {
    if (method === 'GET') return HttpResponse.json(listPage(store, resource, query));
    if (method === 'POST') {
      const invalid = validate(body);
      if (invalid) return invalid;
      return HttpResponse.json(view(store, resource, store.insert(resource, body)), { status: 201 });
    }
  }

  const record = store.list(resource).find((r) => r.id === id);
  if (!record) return notFound();

  if (s.length === 2) {
    if (method === 'GET') return HttpResponse.json(view(store, resource, record));
    if (method === 'PUT') {
      const invalid = validate(body);
      if (invalid) return invalid;
      Object.assign(record, body, { id: record.id });
      return HttpResponse.json(view(store, resource, record));
    }
    if (method === 'DELETE') {
      if (isReferenced(store, resource, record.id)) {
        return error(409, 'in_use', 'Rekord jest powiązany z innymi danymi i nie może zostać usunięty.');
      }
      store.collections.set(resource, store.list(resource).filter((r) => r !== record));
      return new HttpResponse(null, { status: 204 });
    }
  }

  if (resource === 'leagues' && sub === 'teams') return leagueTeams(store, record.id, method, body, subId);
  if (resource === 'leagues' && sub === 'standings') return HttpResponse.json({ items: standings(store, record.id) });
  if (resource === 'leagues' && sub === 'top-scorers') return HttpResponse.json({ items: topScorers(store, record.id) });
  if (resource === 'players' && sub === 'statistics') return HttpResponse.json(statistics(store, record.id, query));
  if (resource === 'matches' && sub === 'lineup') return singleton(store.lineups, record.id, method, body);
  if (resource === 'matches' && sub === 'period-ends') return singleton(store.periodEnds, record.id, method, body);
  if (sub) return nested(store, `${resource}/${record.id}/${sub}`, parentField(resource), record.id, method, body, subId);
  return error(405, 'method_not_allowed', 'Ta metoda HTTP nie jest obsługiwana dla tego adresu.');
}

function validate(body: Record<string, unknown>) {
  const errors: Record<string, string[]> = {};
  for (const field of ['name', 'firstName', 'lastName', 'city']) {
    if (field in body && (typeof body[field] !== 'string' || !(body[field] as string).trim())) {
      errors[field] = ['Pole nie może być puste.'];
    }
  }
  return Object.keys(errors).length ? error(400, 'validation_error', 'Sprawdź wprowadzone dane.', errors) : null;
}

function listPage(store: MockStore, resource: string, query: URLSearchParams) {
  const page = Number(query.get('page') ?? 1);
  const pageSize = Number(query.get('pageSize') ?? 20);
  const search = query.get('search')?.toLowerCase();
  const sort = query.get('sort');
  const desc = query.get('direction') === 'desc';
  const today = new Date().toISOString().slice(0, 10);

  let rows = store.list(resource).map((r) => view(store, resource, r));
  for (const [name, value] of query) {
    if (['page', 'pageSize', 'search', 'sort', 'direction'].includes(name)) continue;
    rows = rows.filter((r) => {
      if (resource === 'teams' && name === 'leagueId') return store.leagueTeams.get(value)?.includes(r.id);
      if (resource === 'matches' && name === 'teamId') return r.hostTeamId === value || r.guestTeamId === value;
      if ((resource === 'players' || resource === 'coaches') && name === 'teamId') {
        const history = store.children(`${resource}/${r.id}/${resource === 'players' ? 'contracts' : 'employments'}`);
        return history.some((c) => c.teamId === value && String(c.startDate) <= today && (!c.endDate || String(c.endDate) >= today));
      }
      return r[name] === value;
    });
  }
  if (search) rows = rows.filter((r) => searchFields.some((f) => String(r[f] ?? '').toLowerCase().includes(search)));
  if (sort) {
    rows.sort((a, b) => {
      const result = compare(a[sort], b[sort]) || compare(Number(a.id) || a.id, Number(b.id) || b.id);
      return desc ? -result : result;
    });
  }
  return { items: rows.slice((page - 1) * pageSize, page * pageSize), page, pageSize, total: rows.length };
}

function compare(a: unknown, b: unknown): number {
  if (typeof a === 'number' && typeof b === 'number') return a - b;
  return String(a ?? '').localeCompare(String(b ?? ''), 'pl');
}

function view(store: MockStore, resource: string, record: Entity): Entity {
  return resource === 'matches' ? { ...record, result: score(store, record as Match) } : { ...record };
}

function score(store: MockStore, match: Match) {
  const events = store.children(`matches/${match.id}/events`);
  const goalsFor = (team: string, opponent: string) =>
    events.filter((e) => (['goal', 'penalty_goal'].includes(String(e.type)) && e.teamId === team) || (e.type === 'own_goal' && e.teamId === opponent)).length;
  return { hostScore: goalsFor(match.hostTeamId, match.guestTeamId), guestScore: goalsFor(match.guestTeamId, match.hostTeamId) };
}

function parentField(resource: string): string {
  return { players: 'playerId', coaches: 'coachId', matches: 'matchId', leagues: 'leagueId' }[resource] ?? 'parentId';
}

function nested(store: MockStore, key: string, field: string, parentId: string, method: string, body: Record<string, unknown>, id?: string) {
  const items = store.children(key);
  if (!id) {
    if (method === 'GET') return HttpResponse.json({ items });
    if (method === 'POST') return HttpResponse.json(store.insertChild(key, { ...body, [field]: parentId }), { status: 201 });
  }
  const record = items.find((r) => r.id === id);
  if (!record) return notFound();
  if (method === 'GET') return HttpResponse.json(record);
  if (method === 'PUT') return HttpResponse.json(Object.assign(record, body, { id: record.id, [field]: parentId }));
  if (method === 'DELETE') {
    store.nested.set(key, items.filter((r) => r !== record));
    return new HttpResponse(null, { status: 204 });
  }
  return error(405, 'method_not_allowed', 'Ta metoda HTTP nie jest obsługiwana dla tego adresu.');
}

function singleton<T>(map: Map<string, T[]>, matchId: string, method: string, body: Record<string, unknown>) {
  if (method === 'PUT') map.set(matchId, (body.items as T[]) ?? []);
  return HttpResponse.json({ items: map.get(matchId) ?? [] });
}

function leagueTeams(store: MockStore, leagueId: string, method: string, body: Record<string, unknown>, teamId?: string) {
  const ids = store.leagueTeams.get(leagueId) ?? [];
  if (method === 'GET' && !teamId) return HttpResponse.json({ items: store.list('teams').filter((t) => ids.includes(t.id)) });
  if (method === 'POST') {
    const team = store.list('teams').find((t) => t.id === body.teamId);
    if (!team) return error(400, 'validation_error', 'Sprawdź wprowadzone dane.', { teamId: ['Wskazana drużyna nie istnieje.'] });
    if (ids.includes(team.id)) return error(409, 'conflict', 'Drużyna już uczestniczy w tej edycji.', { teamId: ['Drużyna już uczestniczy w tej edycji.'] });
    store.leagueTeams.set(leagueId, [...ids, team.id]);
    return HttpResponse.json(team, { status: 201 });
  }
  if (method === 'DELETE' && teamId) {
    if (!ids.includes(teamId)) return notFound();
    store.leagueTeams.set(leagueId, ids.filter((id) => id !== teamId));
    return new HttpResponse(null, { status: 204 });
  }
  return error(405, 'method_not_allowed', 'Ta metoda HTTP nie jest obsługiwana dla tego adresu.');
}

function finishedMatches(store: MockStore, leagueId?: string | null): Match[] {
  return (store.list('matches') as Match[]).filter((m) => m.status === 'finished' && (!leagueId || m.leagueId === leagueId));
}

function standings(store: MockStore, leagueId: string) {
  const teams = store.list('teams').filter((t) => store.leagueTeams.get(leagueId)?.includes(t.id));
  const rows = teams.map((team) => {
    const row = { teamId: team.id, teamName: String(team.name), played: 0, won: 0, drawn: 0, lost: 0, goalsFor: 0, goalsAgainst: 0 };
    for (const match of finishedMatches(store, leagueId)) {
      if (match.hostTeamId !== team.id && match.guestTeamId !== team.id) continue;
      const { hostScore, guestScore } = score(store, match);
      const [own, other] = match.hostTeamId === team.id ? [hostScore, guestScore] : [guestScore, hostScore];
      row.played += 1;
      row.goalsFor += own;
      row.goalsAgainst += other;
      if (own > other) row.won += 1;
      else if (own === other) row.drawn += 1;
      else row.lost += 1;
    }
    return { ...row, goalDifference: row.goalsFor - row.goalsAgainst, points: row.won * 3 + row.drawn };
  });
  rows.sort((a, b) => b.points - a.points || b.goalDifference - a.goalDifference || b.goalsFor - a.goalsFor || a.teamName.localeCompare(b.teamName, 'pl'));
  return rows.map((row) => ({
    position: 1 + rows.filter((o) => o.points > row.points || (o.points === row.points && (o.goalDifference > row.goalDifference || (o.goalDifference === row.goalDifference && o.goalsFor > row.goalsFor)))).length,
    ...row,
  }));
}

function topScorers(store: MockStore, leagueId: string) {
  const goals = new Map<string, number>();
  for (const match of finishedMatches(store, leagueId)) {
    for (const e of store.children(`matches/${match.id}/events`)) {
      if (['goal', 'penalty_goal'].includes(String(e.type))) goals.set(String(e.playerId), (goals.get(String(e.playerId)) ?? 0) + 1);
    }
  }
  const rows = [...goals].map(([playerId, count]) => {
    const player = store.list('players').find((p) => p.id === playerId);
    return { playerId, firstName: String(player?.firstName ?? ''), lastName: String(player?.lastName ?? ''), goals: count };
  });
  rows.sort((a, b) => b.goals - a.goals || a.lastName.localeCompare(b.lastName, 'pl'));
  return rows.map((row) => ({ position: 1 + rows.filter((o) => o.goals > row.goals).length, ...row }));
}

function statistics(store: MockStore, playerId: string, query: URLSearchParams) {
  const teamId = query.get('teamId');
  const stats = { playerId, appearances: 0, minutes: 0, goals: 0, assists: 0, yellowCards: 0, redCards: 0 };
  for (const match of finishedMatches(store, query.get('leagueId'))) {
    const entry = (store.lineups.get(match.id) ?? []).find((i: LineupItem) => i.playerId === playerId && (!teamId || i.teamId === teamId));
    const ends = store.periodEnds.get(match.id) ?? ([] as PeriodEnd[]);
    if (entry?.starting) {
      stats.appearances += 1;
      stats.minutes += 90 + ends.reduce((sum, e) => sum + e.time.added, 0);
    }
    for (const e of store.children(`matches/${match.id}/events`)) {
      if (teamId && e.teamId !== teamId) continue;
      if (e.playerId === playerId && ['goal', 'penalty_goal'].includes(String(e.type))) stats.goals += 1;
      if (e.assistPlayerId === playerId) stats.assists += 1;
      if (e.playerId === playerId && e.type === 'yellow_card') stats.yellowCards += 1;
      if (e.playerId === playerId && e.type === 'red_card') stats.redCards += 1;
    }
  }
  return stats;
}

function isReferenced(store: MockStore, resource: string, id: string): boolean {
  const fields = referencingFields[resource] ?? [];
  const all = [...store.collections.values(), ...store.nested.values()].flat();
  const usedByField = all.some((r) => fields.some((f) => r[f] === id || (Array.isArray(r[f]) && (r[f] as unknown[]).includes(id))));
  const hasChildren = [...store.nested].some(([key, items]) => key.startsWith(`${resource}/${id}/`) && items.length > 0);
  const inLeague = resource === 'teams' && [...store.leagueTeams.values()].some((ids) => ids.includes(id));
  return usedByField || hasChildren || inLeague;
}
