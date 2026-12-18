import { Card, Group, SimpleGrid, Stack, Tabs, Text } from '@mantine/core';
import { useState } from 'react';
import { useApiQuery } from '../../api/hooks';
import type { Entity, PlayerStatistics } from '../../api/types';
import { ErrorState, LoadingState } from '../../components/Feedback';
import { NestedCollection } from '../../components/NestedCollection';
import { RefLink, RefSelect } from '../../components/References';
import { coachRoles, currencies, injuryTypes, optionLabel, positions } from '../../resources/dictionaries';
import type { FieldDef } from '../../resources/types';
import { formatDate, formatMoney } from '../../utils/format';

const period = (row: Entity) => `${formatDate(row.startDate)} – ${row.endDate ? formatDate(row.endDate) : 'bez końca'}`;
const team = (name: string, label: string): FieldDef => ({ name, label, type: 'ref', ref: 'teams', required: true });
const startDate: FieldDef = { name: 'startDate', label: 'Od', type: 'date', required: true };
const endDate: FieldDef = { name: 'endDate', label: 'Do', type: 'date', description: 'Puste pole oznacza brak ustalonego końca.' };

const contractFields: FieldDef[] = [
  team('teamId', 'Drużyna'),
  { name: 'position', label: 'Pozycja', type: 'select', required: true, options: positions },
  startDate,
  endDate,
  { name: 'shirtNumber', label: 'Numer koszulki', type: 'number', min: 1, max: 99 },
  { name: 'salary', label: 'Pensja miesięczna brutto', type: 'money', description: 'Kwota i waluta: obie albo żadna.' },
  { name: 'currency', label: 'Waluta', type: 'select', options: currencies },
];

const transferFields: FieldDef[] = [
  team('fromTeamId', 'Z drużyny'),
  team('toTeamId', 'Do drużyny'),
  { name: 'transferDate', label: 'Data transferu', type: 'date', required: true },
  { name: 'amount', label: 'Kwota transferu', type: 'money', description: 'Kwota i waluta: obie albo żadna.' },
  { name: 'currency', label: 'Waluta', type: 'select', options: currencies },
];

const injuryFields: FieldDef[] = [
  { name: 'type', label: 'Rodzaj', type: 'select', required: true, options: injuryTypes },
  startDate,
  endDate,
  { name: 'description', label: 'Opis', type: 'textarea', maxLength: 1000 },
];

const employmentFields: FieldDef[] = [
  team('teamId', 'Drużyna'),
  { name: 'role', label: 'Rola', type: 'select', required: true, options: coachRoles },
  startDate,
  endDate,
];

export function PlayerExtras({ record }: { record: Entity }) {
  const base = `/players/${record.id}`;
  return (
    <Card withBorder>
      <Tabs defaultValue="contracts" keepMounted={false}>
        <Tabs.List>
          <Tabs.Tab value="contracts">Kontrakty</Tabs.Tab>
          <Tabs.Tab value="transfers">Transfery</Tabs.Tab>
          <Tabs.Tab value="injuries">Kontuzje</Tabs.Tab>
          <Tabs.Tab value="statistics">Statystyki</Tabs.Tab>
        </Tabs.List>
        <Tabs.Panel value="contracts" pt="md">
          <NestedCollection
            path={`${base}/contracts`}
            singular="Kontrakt"
            fields={contractFields}
            columns={[
              { label: 'Drużyna', render: (r) => <RefLink resource="teams" id={r.teamId} /> },
              { label: 'Pozycja', render: (r) => optionLabel(positions, r.position) },
              { label: 'Okres', render: period },
              { label: 'Nr', render: (r) => (r.shirtNumber as number | null) ?? '—' },
              { label: 'Pensja', render: (r) => formatMoney(r.salary, r.currency) },
            ]}
            emptyText="Zawodnik nie ma kontraktów. Okresy kontraktów nie mogą się nakładać."
          />
        </Tabs.Panel>
        <Tabs.Panel value="transfers" pt="md">
          <NestedCollection
            path={`${base}/transfers`}
            singular="Transfer"
            fields={transferFields}
            columns={[
              { label: 'Data', render: (r) => formatDate(r.transferDate) },
              { label: 'Z', render: (r) => <RefLink resource="teams" id={r.fromTeamId} /> },
              { label: 'Do', render: (r) => <RefLink resource="teams" id={r.toTeamId} /> },
              { label: 'Kwota', render: (r) => formatMoney(r.amount, r.currency) },
            ]}
          />
        </Tabs.Panel>
        <Tabs.Panel value="injuries" pt="md">
          <NestedCollection
            path={`${base}/injuries`}
            singular="Kontuzja"
            fields={injuryFields}
            columns={[
              { label: 'Rodzaj', render: (r) => optionLabel(injuryTypes, r.type) },
              { label: 'Okres', render: period },
              { label: 'Opis', render: (r) => String(r.description || '—') },
            ]}
          />
        </Tabs.Panel>
        <Tabs.Panel value="statistics" pt="md">
          <Statistics playerId={record.id} />
        </Tabs.Panel>
      </Tabs>
    </Card>
  );
}

function Statistics({ playerId }: { playerId: string }) {
  const [leagueId, setLeagueId] = useState<string | null>(null);
  const [teamId, setTeamId] = useState<string | null>(null);
  const stats = useApiQuery<PlayerStatistics>(`/players/${playerId}/statistics`, {
    leagueId: leagueId ?? undefined,
    teamId: teamId ?? undefined,
  });
  const tiles: [string, keyof PlayerStatistics][] = [
    ['Występy', 'appearances'],
    ['Minuty', 'minutes'],
    ['Bramki', 'goals'],
    ['Asysty', 'assists'],
    ['Żółte kartki', 'yellowCards'],
    ['Czerwone kartki', 'redCards'],
  ];
  return (
    <Stack>
      <Group grow maw={640}>
        <RefSelect field={{ name: 'leagueId', label: 'Liga', type: 'ref', ref: 'leagues' }} values={{}} value={leagueId} onChange={setLeagueId} />
        <RefSelect field={{ name: 'teamId', label: 'Drużyna', type: 'ref', ref: 'teams' }} values={{}} value={teamId} onChange={setTeamId} />
      </Group>
      {stats.isLoading && <LoadingState />}
      {stats.isError && <ErrorState error={stats.error} onRetry={() => stats.refetch()} />}
      {stats.data && (
        <SimpleGrid cols={{ base: 2, sm: 3, md: 6 }}>
          {tiles.map(([label, key]) => (
            <Card key={key} withBorder padding="sm">
              <Text size="xs" c="dimmed">
                {label}
              </Text>
              <Text size="xl" fw={700}>
                {String(stats.data[key])}
              </Text>
            </Card>
          ))}
        </SimpleGrid>
      )}
      <Text size="xs" c="dimmed">
        Wyliczane z zakończonych meczów. Minuty liczone na podstawie składu, zmian, czerwonych kartek i końców połów.
      </Text>
    </Stack>
  );
}

export function CoachExtras({ record }: { record: Entity }) {
  return (
    <Card withBorder>
      <Text fw={600} mb="sm">
        Historia zatrudnienia
      </Text>
      <NestedCollection
        path={`/coaches/${record.id}/employments`}
        singular="Zatrudnienie"
        fields={employmentFields}
        columns={[
          { label: 'Drużyna', render: (r) => <RefLink resource="teams" id={r.teamId} /> },
          { label: 'Rola', render: (r) => optionLabel(coachRoles, r.role) },
          { label: 'Okres', render: period },
        ]}
      />
    </Card>
  );
}
