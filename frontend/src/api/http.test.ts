import { http, HttpResponse } from 'msw';
import { afterEach, describe, expect, it } from 'vitest';
import { setConfig } from '../config/runtimeConfig';
import { server, testConfig } from '../test/setup';
import { ApiError, apiRequest } from './http';

describe('apiRequest', () => {
  afterEach(testConfig);

  it('kieruje żądanie przez bramkę do wskazanej bazy', async () => {
    const seen: string[] = [];
    server.use(
      http.get('*/db/:db/api/v1/teams', ({ request, params }) => {
        seen.push(`${params.db}?${new URL(request.url).searchParams}`);
        return HttpResponse.json({ items: [], page: 1, pageSize: 20, total: 0 });
      }),
    );
    await apiRequest('mongodb', '/teams', { query: { search: 'Lech', page: 1, empty: '', missing: undefined } });
    expect(seen).toEqual(['mongodb?search=Lech&page=1']);
  });

  it('w trybie direct używa adresu serwisu z konfiguracji', async () => {
    setConfig({
      databases: [{ key: 'relational', label: 'Relacyjna', mode: 'direct', directUrl: 'http://localhost:8001/' }],
      defaultDatabase: 'relational',
    });
    let url = '';
    server.use(
      http.get('http://localhost:8001/api/v1/info', ({ request }) => {
        url = request.url;
        return HttpResponse.json({ database: 'relational', apiVersion: 'v1' });
      }),
    );
    await expect(apiRequest('relational', '/info')).resolves.toEqual({ database: 'relational', apiVersion: 'v1' });
    expect(url).toBe('http://localhost:8001/api/v1/info');
  });

  it('zamienia odpowiedź błędu kontraktu na ApiError z polami', async () => {
    server.use(
      http.post('*/db/relational/api/v1/countries', () =>
        HttpResponse.json(
          { code: 'conflict', message: 'Kraj o tym kodzie już istnieje.', errors: { isoCode: ['Zajęty kod.'] } },
          { status: 409 },
        ),
      ),
    );
    const error = await apiRequest('relational', '/countries', { method: 'POST', body: {} }).catch((e: unknown) => e);
    expect(error).toBeInstanceOf(ApiError);
    expect(error).toMatchObject({ status: 409, code: 'conflict', errors: { isoCode: ['Zajęty kod.'] } });
  });

  it('daje czytelny komunikat, gdy odpowiedź błędu nie ma treści', async () => {
    server.use(http.get('*/db/relational/api/v1/teams/1', () => new HttpResponse(null, { status: 503 })));
    await expect(apiRequest('relational', '/teams/1')).rejects.toMatchObject({
      status: 503,
      message: 'Baza jest chwilowo niedostępna.',
    });
  });

  it('błąd sieci ma status 0', async () => {
    server.use(http.get('*/db/relational/api/v1/teams', () => HttpResponse.error()));
    await expect(apiRequest('relational', '/teams')).rejects.toMatchObject({ status: 0, isNetwork: true });
  });

  it('204 zwraca undefined', async () => {
    server.use(http.delete('*/db/relational/api/v1/teams/1', () => new HttpResponse(null, { status: 204 })));
    await expect(apiRequest('relational', '/teams/1', { method: 'DELETE' })).resolves.toBeUndefined();
  });
});
