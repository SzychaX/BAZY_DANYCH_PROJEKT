import {
  ActionIcon,
  Alert,
  Badge,
  Button,
  Card,
  Checkbox,
  Group,
  NumberInput,
  SimpleGrid,
  Stack,
  Switch,
  Table,
  Tabs,
  Text,
  Title,
} from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { IconDeviceFloppy, IconTrash } from '@tabler/icons-react';
import { useMemo, useState } from 'react';
import { useApiMutation, useApiQuery } from '../../api/hooks';
import { ApiError, errorMessage } from '../../api/http';
import type { Entity, Items, LineupItem, Match, MatchTime, PeriodEnd } from '../../api/types';
import { ErrorState, LoadingState } from '../../components/Feedback';
import { NestedCollection } from '../../components/NestedCollection';
import { useEntityLabels } from '../../components/entityLabels';
import { RefLink, RefSelect } from '../../components/References';
import { eventTypes, matchStatuses, optionLabel, type Option } from '../../resources/dictionaries';
import { statusColors } from '../../resources/definitions';
import type { FieldDef, FormValues } from '../../resources/types';
import { formatDateTime, formatMatchTime } from '../../utils/format';

const periodOptions: Option[] = [
  { value: '1', label: '1. połowa' },
  { value: '2', label: '2. połowa' },
];
const timeAliases = { time: 'minute', 'time.minute': 'minute', 'time.added': 'added', period: 'period' };

/** Wspólne pola czasu i kolejności zdarzeń oraz zmian. */
const timeFields: FieldDef[] = [
  { name: 'period', label: 'Połowa', type: 'select', required: true, options: periodOptions },
  { name: 'minute', label: 'Minuta', type: 'number', required: true, min: 0, max: 90, description: '1. połowa: 0–45, 2. połowa: 46–90' },
  { name: 'added', label: 'Doliczony czas', type: 'number', required: true, min: 0, description: 'Tylko w 45. lub 90. minucie' },
  { name: 'sequence', label: 'Kolejność', type: 'number', required: true, min: 1, description: 'Rozstrzyga kolejność zdarzeń w tej samej minucie' },
];

const timeValues = (row: Entity | null, nextSequence: number): FormValues => ({
  period: row ? String(row.period) : '1',
  minute: row ? (row.time as MatchTime).minute : '',
  added: row ? (row.time as MatchTime).added : 0,
  sequence: row ? (row.sequence as number) : nextSequence,
});

const timeBody = (v: FormValues) => ({
  period: Number(v.period),
  time: { minute: Number(v.minute), added: Number(v.added ?? 0) },
  sequence: Number(v.sequence),
});

export function MatchExtras({ record }: { record: Entity }) {
  const match = record as Match;
  const base = `/matches/${match.id}`;
  const lineup = useApiQuery<Items<LineupItem>>(`${base}/lineup`);
  const events = useApiQuery<Items<Entity>>(`${base}/events`);
  const substitutions = useApiQuery<Items<Entity>>(`${base}/substitutions`);
  const teamNames = useEntityLabels('teams', [match.hostTeamId, match.guestTeamId]);
  const playerNames = useEntityLabels('players', (lineup.data?.items ?? []).map((i) => i.playerId));

  const teamOptions: Option[] = [
    { value: match.hostTeamId, label: `${teamNames[match.hostTeamId]} (gospodarz)` },
    { value: match.guestTeamId, label: `${teamNames[match.guestTeamId]} (gość)` },
  ];
  const lineupOptions = (teamId: unknown, filter: (i: LineupItem) => boolean = () => true): Option[] =>
    (lineup.data?.items ?? [])
      .filter((i) => i.teamId === teamId && filter(i))
      .map((i) => ({ value: i.playerId, label: `${playerNames[i.playerId] ?? i.playerId}${i.starting ? '' : ' (rezerwowy)'}` }));

  const nextSequence =
    Math.max(0, ...[...(events.data?.items ?? []), ...(substitutions.data?.items ?? [])].map((r) => Number(r.sequence))) + 1;
  const noLineup = lineup.data && lineup.data.items.length === 0 ? 'Najpierw zapisz skład meczu.' : undefined;

  const eventFields: FieldDef[] = [
    { name: 'type', label: 'Rodzaj', type: 'select', required: true, options: eventTypes },
    { name: 'teamId', label: 'Drużyna zawodnika', type: 'select', required: true, options: teamOptions, description: 'Przy bramce samobójczej: drużyna strzelca.' },
    { name: 'playerId', label: 'Zawodnik', type: 'select', required: true, dependsOn: ['teamId'], dynamicOptions: (v) => lineupOptions(v.teamId) },
    { name: 'assistPlayerId', label: 'Asysta', type: 'select', dependsOn: ['teamId'], dynamicOptions: (v) => lineupOptions(v.teamId).filter((o) => o.value !== v.playerId) },
    ...timeFields,
    { name: 'description', label: 'Opis', type: 'textarea', maxLength: 1000 },
  ];
  const substitutionFields: FieldDef[] = [
    { name: 'teamId', label: 'Drużyna', type: 'select', required: true, options: teamOptions },
    { name: 'playerOutId', label: 'Schodzi', type: 'select', required: true, dependsOn: ['teamId'], dynamicOptions: (v) => lineupOptions(v.teamId) },
    { name: 'playerInId', label: 'Wchodzi', type: 'select', required: true, dependsOn: ['teamId'], dynamicOptions: (v) => lineupOptions(v.teamId, (i) => !i.starting) },
    ...timeFields,
  ];

  return (
    <Stack>
      <Card withBorder>
        <Group justify="center" gap="xl" wrap="wrap">
          <Title order={3}>
            <RefLink resource="teams" id={match.hostTeamId} />
          </Title>
          <Title order={1}>
            {match.result ? `${match.result.hostScore} : ${match.result.guestScore}` : '– : –'}
          </Title>
          <Title order={3}>
            <RefLink resource="teams" id={match.guestTeamId} />
          </Title>
        </Group>
        <Group justify="center" mt="xs" gap="sm">
          <Badge color={statusColors[match.status] ?? 'gray'} variant="light">
            {optionLabel(matchStatuses, match.status)}
          </Badge>
          <Text size="sm" c="dimmed">
            {formatDateTime(match.gameDate)}
          </Text>
        </Group>
        <Text size="xs" c="dimmed" ta="center" mt="xs">
          Wynik wynika z zapisanych bramek i nie jest edytowany osobno.
        </Text>
      </Card>

      <Card withBorder>
        <Tabs defaultValue="lineup" keepMounted={false}>
          <Tabs.List>
            <Tabs.Tab value="lineup">Skład</Tabs.Tab>
            <Tabs.Tab value="events">Zdarzenia</Tabs.Tab>
            <Tabs.Tab value="substitutions">Zmiany</Tabs.Tab>
            <Tabs.Tab value="period-ends">Końce połów</Tabs.Tab>
          </Tabs.List>
          <Tabs.Panel value="lineup" pt="md">
            {lineup.isLoading && <LoadingState />}
            {lineup.isError && <ErrorState error={lineup.error} onRetry={() => lineup.refetch()} />}
            {lineup.data && (
              <LineupEditor
                key={JSON.stringify(lineup.data.items)}
                path={`${base}/lineup`}
                match={match}
                initial={lineup.data.items}
                teamNames={teamNames}
              />
            )}
          </Tabs.Panel>
          <Tabs.Panel value="events" pt="md">
            <NestedCollection
              path={`${base}/events`}
              singular="Zdarzenie"
              fields={eventFields}
              addDisabledReason={noLineup}
              errorAliases={timeAliases}
              toValues={(row) => ({
                type: row?.type ?? 'goal',
                teamId: row?.teamId ?? null,
                playerId: row?.playerId ?? null,
                assistPlayerId: row?.assistPlayerId ?? null,
                description: row?.description ?? '',
                ...timeValues(row, nextSequence),
              })}
              toBody={(v) => ({
                type: v.type,
                teamId: v.teamId,
                playerId: v.playerId,
                assistPlayerId: v.assistPlayerId || null,
                ...timeBody(v),
                description: typeof v.description === 'string' ? v.description.trim() : '',
              })}
              columns={[
                { label: 'Czas', render: (r) => `${formatMatchTime(r.time as MatchTime)} (${r.period}. poł.)` },
                { label: 'Zdarzenie', render: (r) => optionLabel(eventTypes, r.type) },
                { label: 'Zawodnik', render: (r) => <RefLink resource="players" id={r.playerId} /> },
                { label: 'Asysta', render: (r) => (r.assistPlayerId ? <RefLink resource="players" id={r.assistPlayerId} /> : '—') },
                { label: 'Drużyna', render: (r) => teamNames[String(r.teamId)] },
              ]}
              emptyText="Brak zdarzeń."
            />
          </Tabs.Panel>
          <Tabs.Panel value="substitutions" pt="md">
            <NestedCollection
              path={`${base}/substitutions`}
              singular="Zmiana"
              fields={substitutionFields}
              addDisabledReason={noLineup}
              errorAliases={timeAliases}
              toValues={(row) => ({
                teamId: row?.teamId ?? null,
                playerOutId: row?.playerOutId ?? null,
                playerInId: row?.playerInId ?? null,
                ...timeValues(row, nextSequence),
              })}
              toBody={(v) => ({ teamId: v.teamId, playerOutId: v.playerOutId, playerInId: v.playerInId, ...timeBody(v) })}
              columns={[
                { label: 'Czas', render: (r) => `${formatMatchTime(r.time as MatchTime)} (${r.period}. poł.)` },
                { label: 'Drużyna', render: (r) => teamNames[String(r.teamId)] },
                { label: 'Schodzi', render: (r) => <RefLink resource="players" id={r.playerOutId} /> },
                { label: 'Wchodzi', render: (r) => <RefLink resource="players" id={r.playerInId} /> },
              ]}
              emptyText="Brak zmian."
            />
          </Tabs.Panel>
          <Tabs.Panel value="period-ends" pt="md">
            <PeriodEndsEditor path={`${base}/period-ends`} />
          </Tabs.Panel>
        </Tabs>
      </Card>
    </Stack>
  );
}

interface LineupEditorProps {
  path: string;
  match: Match;
  initial: LineupItem[];
  teamNames: Record<string, string>;
}

/** Skład zapisuje się w całości (PUT), więc edytujemy go lokalnie i wysyłamy jednym żądaniem. */
function LineupEditor({ path, match, initial, teamNames }: LineupEditorProps) {
  const [items, setItems] = useState<LineupItem[]>(initial);
  const [error, setError] = useState<string | null>(null);
  const mutation = useApiMutation<Items<LineupItem>>();
  const names = useEntityLabels('players', items.map((i) => i.playerId));
  const dirty = JSON.stringify(items) !== JSON.stringify(initial);

  const save = async () => {
    setError(null);
    try {
      await mutation.mutateAsync({ method: 'PUT', path, body: { items } });
      notifications.show({ color: 'green', message: 'Zapisano skład.' });
    } catch (e) {
      const details = e instanceof ApiError ? Object.values(e.errors).flat() : [];
      setError([errorMessage(e), ...details].join(' '));
    }
  };

  return (
    <Stack>
      {error && (
        <Alert color="red" title="Nie zapisano składu">
          {error}
        </Alert>
      )}
      <SimpleGrid cols={{ base: 1, md: 2 }}>
        {[match.hostTeamId, match.guestTeamId].map((teamId) => (
          <TeamLineup
            key={teamId}
            title={teamNames[teamId] ?? ''}
            teamId={teamId}
            items={items.filter((i) => i.teamId === teamId)}
            names={names}
            onAdd={(playerId) =>
              !items.some((i) => i.playerId === playerId) &&
              setItems([...items, { teamId, playerId, starting: items.filter((i) => i.teamId === teamId && i.starting).length < 11 }])
            }
            onToggle={(playerId, starting) => setItems(items.map((i) => (i.playerId === playerId ? { ...i, starting } : i)))}
            onRemove={(playerId) => setItems(items.filter((i) => i.playerId !== playerId))}
          />
        ))}
      </SimpleGrid>
      <Group justify="flex-end">
        <Button variant="default" disabled={!dirty} onClick={() => setItems(initial)}>
          Przywróć
        </Button>
        <Button leftSection={<IconDeviceFloppy size={16} />} disabled={!dirty} loading={mutation.isPending} onClick={save}>
          Zapisz skład
        </Button>
      </Group>
    </Stack>
  );
}

interface TeamLineupProps {
  title: string;
  teamId: string;
  items: LineupItem[];
  names: Record<string, string>;
  onAdd: (playerId: string) => void;
  onToggle: (playerId: string, starting: boolean) => void;
  onRemove: (playerId: string) => void;
}

function TeamLineup({ title, teamId, items, names, onAdd, onToggle, onRemove }: TeamLineupProps) {
  const field = useMemo<FieldDef>(
    () => ({ name: 'playerId', label: 'Dodaj zawodnika', type: 'ref', ref: 'players', refFilter: () => ({ teamId }) }),
    [teamId],
  );
  return (
    <Card withBorder>
      <Text fw={600} mb="xs">
        {title}
      </Text>
      <RefSelect field={field} values={{}} value={null} onChange={(id) => id && onAdd(id)} />
      <Text size="xs" c="dimmed" mt={4}>
        Lista obejmuje zawodników z aktualnym kontraktem w tej drużynie.
      </Text>
      <Table mt="sm">
        <Table.Tbody>
          {items.map((item) => (
            <Table.Tr key={item.playerId}>
              <Table.Td>{names[item.playerId] ?? item.playerId}</Table.Td>
              <Table.Td>
                <Switch
                  size="sm"
                  label={item.starting ? 'Pierwszy skład' : 'Rezerwowy'}
                  checked={item.starting}
                  onChange={(e) => onToggle(item.playerId, e.currentTarget.checked)}
                />
              </Table.Td>
              <Table.Td w={40}>
                <ActionIcon variant="subtle" color="red" aria-label="Usuń ze składu" onClick={() => onRemove(item.playerId)}>
                  <IconTrash size={16} />
                </ActionIcon>
              </Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
      {items.length === 0 && (
        <Text size="sm" c="dimmed" mt="sm">
          Brak zawodników w składzie.
        </Text>
      )}
    </Card>
  );
}

/** Rzeczywiste końce połów (45+x, 90+x), potrzebne do naliczania minut. */
function PeriodEndsEditor({ path }: { path: string }) {
  const query = useApiQuery<Items<PeriodEnd>>(path);
  if (query.isLoading) return <LoadingState />;
  if (query.isError) return <ErrorState error={query.error} onRetry={() => query.refetch()} />;
  return <PeriodEndsForm key={JSON.stringify(query.data?.items)} path={path} initial={query.data?.items ?? []} />;
}

function PeriodEndsForm({ path, initial }: { path: string; initial: PeriodEnd[] }) {
  const mutation = useApiMutation();
  const [error, setError] = useState<string | null>(null);
  const [halves, setHalves] = useState(() =>
    [1, 2].map((period) => {
      const end = initial.find((e) => e.period === period);
      return { period, recorded: Boolean(end), added: end?.time.added ?? 0 };
    }),
  );

  const save = async () => {
    setError(null);
    const items = halves
      .filter((h) => h.recorded)
      .map((h) => ({ period: h.period, time: { minute: h.period === 1 ? 45 : 90, added: h.added } }));
    try {
      await mutation.mutateAsync({ method: 'PUT', path, body: { items } });
      notifications.show({ color: 'green', message: 'Zapisano końce połów.' });
    } catch (e) {
      const details = e instanceof ApiError ? Object.values(e.errors).flat() : [];
      setError([errorMessage(e), ...details].join(' '));
    }
  };

  return (
    <Stack maw={520}>
      {error && (
        <Alert color="red" title="Nie zapisano">
          {error}
        </Alert>
      )}
      {halves.map((half, index) => (
        <Group key={half.period} align="flex-end">
          <Checkbox
            label={`${half.period}. połowa zakończona`}
            checked={half.recorded}
            onChange={(e) => setHalves(halves.map((h, i) => (i === index ? { ...h, recorded: e.currentTarget.checked } : h)))}
            w={200}
          />
          <NumberInput
            label={`Czas doliczony po ${half.period === 1 ? 45 : 90}. minucie`}
            min={0}
            max={30}
            allowDecimal={false}
            value={half.added}
            disabled={!half.recorded}
            onChange={(v) => setHalves(halves.map((h, i) => (i === index ? { ...h, added: Number(v) || 0 } : h)))}
            w={220}
          />
        </Group>
      ))}
      <Group>
        <Button leftSection={<IconDeviceFloppy size={16} />} loading={mutation.isPending} onClick={save}>
          Zapisz
        </Button>
      </Group>
    </Stack>
  );
}
