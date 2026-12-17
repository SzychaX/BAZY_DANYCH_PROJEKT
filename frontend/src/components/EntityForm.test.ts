import { describe, expect, it } from 'vitest';
import { resources } from '../resources/definitions';
import { toFormValues, toPayload } from './formValues';

describe('toPayload', () => {
  it('wysyła wszystkie pola, a puste pola opcjonalne jako null', () => {
    const fields = resources.teams.fields;
    const payload = toPayload(fields, {
      name: '  Legia  ',
      city: 'Warszawa',
      foundedYear: 1916,
      countryId: '1',
      homeStadiumId: null,
    });
    expect(payload).toEqual({ name: 'Legia', city: 'Warszawa', foundedYear: 1916, countryId: '1', homeStadiumId: null });
  });

  it('pusta liczba opcjonalna staje się null', () => {
    const payload = toPayload(resources.stadiums.fields, { name: 'A', city: 'B', capacity: '', countryId: '1' });
    expect(payload.capacity).toBeNull();
  });

  it('kod kraju jest zamieniany na wielkie litery', () => {
    expect(toPayload(resources.countries.fields, { name: 'Polska', isoCode: 'pl' }).isoCode).toBe('PL');
  });

  it('kwota pozostaje łańcuchem, a pusta kwota to null', () => {
    const fields = [{ name: 'salary', label: 'Pensja', type: 'money' as const }];
    expect(toPayload(fields, { salary: ' 1200.50 ' })).toEqual({ salary: '1200.50' });
    expect(toPayload(fields, { salary: '' })).toEqual({ salary: null });
  });

  it('data z godziną jest wysyłana w UTC z oznaczeniem strefy', () => {
    const fields = [{ name: 'gameDate', label: 'Data', type: 'datetime' as const }];
    const local = '2026-03-01 19:00:00';
    const iso = toPayload(fields, { gameDate: local }).gameDate as string;
    expect(iso).toMatch(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$/);
    expect(new Date(iso).getTime()).toBe(new Date('2026-03-01T19:00:00').getTime());
  });

  it('wartości formularza z rekordu i z powrotem zachowują dane', () => {
    const record = { id: '7', name: 'Stadion', city: 'Łódź', capacity: null, countryId: '1' };
    const fields = resources.stadiums.fields;
    expect(toPayload(fields, toFormValues(fields, record))).toEqual({ name: 'Stadion', city: 'Łódź', capacity: null, countryId: '1' });
  });
});
