import { Badge } from '@mantine/core';
import type { Match } from '../api/types';
import { MatchScore } from '../components/MatchScore';
import { formatDate, formatDateTime, personName } from '../utils/format';
import { matchStatuses, optionLabel } from './dictionaries';
import type { FieldDef, ResourceDef, ResourceKey } from './types';

// Pola, filtry, wyszukiwanie i sortowanie według kontraktu v1 (sekcje 2 i 6).

const countryField: FieldDef = { name: 'countryId', label: 'Kraj', type: 'ref', ref: 'countries', required: true };
const personFields: FieldDef[] = [
  { name: 'firstName', label: 'Imię', type: 'text', required: true, maxLength: 80 },
  { name: 'lastName', label: 'Nazwisko', type: 'text', required: true, maxLength: 80 },
];
const personSorts = [
  { value: 'lastName', label: 'Nazwisko' },
  { value: 'firstName', label: 'Imię' },
];

export const statusColors: Record<string, string> = {
  scheduled: 'gray',
  in_progress: 'orange',
  finished: 'green',
  cancelled: 'red',
};

export const resources: Record<ResourceKey, ResourceDef> = {
  countries: {
    key: 'countries',
    path: '/countries',
    title: 'Kraje',
    singular: 'Kraj',
    label: (r) => `${r.name} (${r.isoCode})`,
    fields: [
      { name: 'name', label: 'Nazwa', type: 'text', required: true, maxLength: 150 },
      {
        name: 'isoCode',
        label: 'Kod ISO',
        type: 'text',
        required: true,
        upperCase: true,
        maxLength: 2,
        pattern: { value: /^[A-Za-z]{2}$/, message: 'Dwie litery ISO 3166-1 alpha-2, np. PL.' },
      },
    ],
    columns: [
      { key: 'name', label: 'Nazwa' },
      { key: 'isoCode', label: 'Kod ISO' },
    ],
    searchable: true,
    sorts: [{ value: 'name', label: 'Nazwa' }],
    filters: [],
  },
  competitions: {
    key: 'competitions',
    path: '/competitions',
    title: 'Rozgrywki',
    singular: 'Rozgrywki',
    label: (r) => String(r.name),
    fields: [
      { name: 'name', label: 'Nazwa', type: 'text', required: true, maxLength: 150 },
      countryField,
      { name: 'tier', label: 'Poziom', type: 'number', required: true, min: 1 },
    ],
    columns: [
      { key: 'name', label: 'Nazwa' },
      { key: 'countryId', label: 'Kraj', ref: 'countries' },
      { key: 'tier', label: 'Poziom' },
    ],
    searchable: true,
    sorts: [
      { value: 'name', label: 'Nazwa' },
      { value: 'tier', label: 'Poziom' },
    ],
    filters: [{ name: 'countryId', label: 'Kraj', ref: 'countries' }],
  },
  seasons: {
    key: 'seasons',
    path: '/seasons',
    title: 'Sezony',
    singular: 'Sezon',
    label: (r) => String(r.name),
    fields: [
      { name: 'name', label: 'Nazwa', type: 'text', required: true, maxLength: 50 },
      { name: 'startDate', label: 'Początek', type: 'date', required: true },
      { name: 'endDate', label: 'Koniec', type: 'date', required: true },
    ],
    columns: [
      { key: 'name', label: 'Nazwa' },
      { key: 'startDate', label: 'Początek', render: (r) => formatDate(r.startDate) },
      { key: 'endDate', label: 'Koniec', render: (r) => formatDate(r.endDate) },
    ],
    searchable: true,
    sorts: [
      { value: 'name', label: 'Nazwa' },
      { value: 'startDate', label: 'Początek' },
    ],
    filters: [],
  },
  leagues: {
    key: 'leagues',
    path: '/leagues',
    title: 'Ligi',
    singular: 'Edycja ligi',
    label: (r) => String(r.name),
    fields: [
      { name: 'competitionId', label: 'Rozgrywki', type: 'ref', ref: 'competitions', required: true },
      { name: 'seasonId', label: 'Sezon', type: 'ref', ref: 'seasons', required: true },
      { name: 'name', label: 'Nazwa edycji', type: 'text', required: true, maxLength: 150 },
    ],
    columns: [
      { key: 'name', label: 'Nazwa' },
      { key: 'competitionId', label: 'Rozgrywki', ref: 'competitions' },
      { key: 'seasonId', label: 'Sezon', ref: 'seasons' },
    ],
    searchable: true,
    sorts: [{ value: 'name', label: 'Nazwa' }],
    filters: [
      { name: 'competitionId', label: 'Rozgrywki', ref: 'competitions' },
      { name: 'seasonId', label: 'Sezon', ref: 'seasons' },
    ],
  },
  stadiums: {
    key: 'stadiums',
    path: '/stadiums',
    title: 'Stadiony',
    singular: 'Stadion',
    label: (r) => String(r.name),
    fields: [
      { name: 'name', label: 'Nazwa', type: 'text', required: true, maxLength: 150 },
      { name: 'city', label: 'Miasto', type: 'text', required: true, maxLength: 100 },
      { name: 'capacity', label: 'Pojemność', type: 'number', min: 1, description: 'Puste pole oznacza brak danych.' },
      countryField,
    ],
    columns: [
      { key: 'name', label: 'Nazwa' },
      { key: 'city', label: 'Miasto' },
      { key: 'capacity', label: 'Pojemność' },
      { key: 'countryId', label: 'Kraj', ref: 'countries' },
    ],
    searchable: true,
    sorts: [
      { value: 'name', label: 'Nazwa' },
      { value: 'city', label: 'Miasto' },
      { value: 'capacity', label: 'Pojemność' },
    ],
    filters: [{ name: 'countryId', label: 'Kraj', ref: 'countries' }],
  },
  teams: {
    key: 'teams',
    path: '/teams',
    title: 'Drużyny',
    singular: 'Drużyna',
    label: (r) => String(r.name),
    fields: [
      { name: 'name', label: 'Nazwa', type: 'text', required: true, maxLength: 150 },
      { name: 'city', label: 'Miasto', type: 'text', required: true, maxLength: 100 },
      { name: 'foundedYear', label: 'Rok założenia', type: 'number', required: true, min: 1800, max: new Date().getFullYear() },
      countryField,
      { name: 'homeStadiumId', label: 'Stadion domowy', type: 'ref', ref: 'stadiums' },
    ],
    columns: [
      { key: 'name', label: 'Nazwa' },
      { key: 'city', label: 'Miasto' },
      { key: 'foundedYear', label: 'Rok założenia' },
      { key: 'countryId', label: 'Kraj', ref: 'countries' },
    ],
    searchable: true,
    sorts: [
      { value: 'name', label: 'Nazwa' },
      { value: 'city', label: 'Miasto' },
      { value: 'foundedYear', label: 'Rok założenia' },
    ],
    filters: [
      { name: 'countryId', label: 'Kraj', ref: 'countries' },
      { name: 'leagueId', label: 'Liga', ref: 'leagues' },
    ],
  },
  players: {
    key: 'players',
    path: '/players',
    title: 'Zawodnicy',
    singular: 'Zawodnik',
    label: (r) => personName(r),
    fields: [
      ...personFields,
      { name: 'birthDate', label: 'Data urodzenia', type: 'date', required: true, notFuture: true },
      countryField,
    ],
    columns: [
      { key: 'lastName', label: 'Nazwisko' },
      { key: 'firstName', label: 'Imię' },
      { key: 'birthDate', label: 'Data urodzenia', render: (r) => formatDate(r.birthDate) },
      { key: 'countryId', label: 'Kraj', ref: 'countries' },
    ],
    searchable: true,
    sorts: personSorts,
    filters: [
      { name: 'countryId', label: 'Kraj', ref: 'countries' },
      { name: 'teamId', label: 'Drużyna', ref: 'teams' },
    ],
  },
  coaches: {
    key: 'coaches',
    path: '/coaches',
    title: 'Trenerzy',
    singular: 'Trener',
    label: (r) => personName(r),
    fields: [
      ...personFields,
      { name: 'birthDate', label: 'Data urodzenia', type: 'date', required: true, notFuture: true },
      countryField,
    ],
    columns: [
      { key: 'lastName', label: 'Nazwisko' },
      { key: 'firstName', label: 'Imię' },
      { key: 'birthDate', label: 'Data urodzenia', render: (r) => formatDate(r.birthDate) },
      { key: 'countryId', label: 'Kraj', ref: 'countries' },
    ],
    searchable: true,
    sorts: personSorts,
    filters: [
      { name: 'countryId', label: 'Kraj', ref: 'countries' },
      { name: 'teamId', label: 'Drużyna', ref: 'teams' },
    ],
  },
  referees: {
    key: 'referees',
    path: '/referees',
    title: 'Sędziowie',
    singular: 'Sędzia',
    label: (r) => personName(r),
    fields: [...personFields, countryField],
    columns: [
      { key: 'lastName', label: 'Nazwisko' },
      { key: 'firstName', label: 'Imię' },
      { key: 'countryId', label: 'Kraj', ref: 'countries' },
    ],
    searchable: true,
    sorts: personSorts,
    filters: [{ name: 'countryId', label: 'Kraj', ref: 'countries' }],
  },
  matches: {
    key: 'matches',
    path: '/matches',
    title: 'Mecze',
    singular: 'Mecz',
    label: (r) => `Mecz z ${formatDateTime(r.gameDate)}`,
    fields: [
      { name: 'leagueId', label: 'Edycja ligi', type: 'ref', ref: 'leagues', required: true },
      {
        name: 'roundId',
        label: 'Kolejka',
        type: 'ref',
        required: true,
        dependsOn: ['leagueId'],
        optionsPath: (v) => (v.leagueId ? `/leagues/${v.leagueId}/rounds` : null),
        itemPath: (v) => (v.leagueId && v.roundId ? `/leagues/${v.leagueId}/rounds/${v.roundId}` : null),
      },
      {
        name: 'hostTeamId',
        label: 'Gospodarz',
        type: 'ref',
        ref: 'teams',
        required: true,
        dependsOn: ['leagueId'],
        optionsPath: (v) => (v.leagueId ? `/leagues/${v.leagueId}/teams` : null),
      },
      {
        name: 'guestTeamId',
        label: 'Gość',
        type: 'ref',
        ref: 'teams',
        required: true,
        dependsOn: ['leagueId'],
        optionsPath: (v) => (v.leagueId ? `/leagues/${v.leagueId}/teams` : null),
      },
      { name: 'stadiumId', label: 'Stadion', type: 'ref', ref: 'stadiums', required: true },
      { name: 'refereeIds', label: 'Sędziowie', type: 'refs', ref: 'referees' },
      { name: 'gameDate', label: 'Data i godzina', type: 'datetime', required: true },
      { name: 'status', label: 'Status', type: 'select', required: true, options: matchStatuses },
    ],
    columns: [
      { key: 'gameDate', label: 'Termin', render: (r) => formatDateTime(r.gameDate) },
      { key: 'hostTeamId', label: 'Gospodarz', ref: 'teams' },
      { key: 'result', label: 'Wynik', render: (r) => <MatchScore match={r as Match} /> },
      { key: 'guestTeamId', label: 'Gość', ref: 'teams' },
      {
        key: 'status',
        label: 'Status',
        render: (r) => (
          <Badge color={statusColors[String(r.status)] ?? 'gray'} variant="light">
            {optionLabel(matchStatuses, r.status)}
          </Badge>
        ),
      },
    ],
    searchable: false,
    sorts: [{ value: 'gameDate', label: 'Termin' }],
    filters: [
      { name: 'leagueId', label: 'Liga', ref: 'leagues' },
      { name: 'teamId', label: 'Drużyna', ref: 'teams' },
      { name: 'status', label: 'Status', options: matchStatuses },
    ],
  },
};

export const resourceOrder: ResourceKey[] = [
  'matches',
  'leagues',
  'teams',
  'players',
  'coaches',
  'referees',
  'stadiums',
  'competitions',
  'seasons',
  'countries',
];

export function getResource(key: string | undefined): ResourceDef | undefined {
  return key && key in resources ? resources[key as ResourceKey] : undefined;
}
