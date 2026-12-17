import { ActionIcon, Button, Card, Group, Stack, Table, Tabs, Text } from '@mantine/core';
import { IconPlus, IconTrash } from '@tabler/icons-react';
import { useState } from 'react';
import { Link } from 'react-router';
import { useApiMutation, useApiQuery } from '../../api/hooks';
import { errorMessage } from '../../api/http';
import type { Entity, Items, Match, Page, Standing, TopScorer } from '../../api/types';
import { confirmDelete } from '../../components/confirmDelete';
import { EmptyState, ErrorState, LoadingState } from '../../components/Feedback';
import { NestedCollection } from '../../components/NestedCollection';
import { RefLink, RefSelect } from '../../components/References';
import { useDatabase } from '../../database/useDatabase';
import { MatchScore } from '../../components/MatchScore';
import { formatDateTime } from '../../utils/format';

export function LeagueExtras({ record }: { record: Entity }) {
  const base = `/leagues/${record.id}`;
  return (
    <Card withBorder>
      <Tabs defaultValue="standings" keepMounted={false}>
        <Tabs.List>
          <Tabs.Tab value="standings">Tabela</Tabs.Tab>
          <Tabs.Tab value="scorers">Strzelcy</Tabs.Tab>
          <Tabs.Tab value="matches">Terminarz</Tabs.Tab>
          <Tabs.Tab value="teams">Drużyny</Tabs.Tab>
          <Tabs.Tab value="rounds">Kolejki</Tabs.Tab>
        </Tabs.List>
        <Tabs.Panel value="standings" pt="md">
          <StandingsTable path={`${base}/standings`} />
        </Tabs.Panel>
        <Tabs.Panel value="scorers" pt="md">
          <TopScorersTable path={`${base}/top-scorers`} />
        </Tabs.Panel>
        <Tabs.Panel value="matches" pt="md">
          <LeagueMatches leagueId={record.id} />
        </Tabs.Panel>
        <Tabs.Panel value="teams" pt="md">
          <LeagueTeams path={`${base}/teams`} />
        </Tabs.Panel>
        <Tabs.Panel value="rounds" pt="md">
          <NestedCollection
            path={`${base}/rounds`}
            singular="Kolejka"
            fields={[{ name: 'number', label: 'Numer kolejki', type: 'number', required: true, min: 1 }]}
            columns={[{ label: 'Numer', render: (row) => `Kolejka ${row.number}` }]}
            emptyText="Ta edycja nie ma jeszcze kolejek."
          />
        </Tabs.Panel>
      </Tabs>
    </Card>
  );
}

function StandingsTable({ path }: { path: string }) {
  const standings = useApiQuery<Items<Standing>>(path);
  if (standings.isLoading) return <LoadingState />;
  if (standings.isError) return <ErrorState error={standings.error} onRetry={() => standings.refetch()} />;
  if (!standings.data?.items.length) return <EmptyState>Dodaj drużyny do edycji, aby zobaczyć tabelę.</EmptyState>;
  return (
    <Table.ScrollContainer minWidth={640}>
      <Table striped>
        <Table.Thead>
          <Table.Tr>
            {['#', 'Drużyna', 'M', 'Z', 'R', 'P', 'Bramki', 'Bilans', 'Pkt'].map((h) => (
              <Table.Th key={h}>{h}</Table.Th>
            ))}
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {standings.data.items.map((row) => (
            <Table.Tr key={row.teamId}>
              <Table.Td>{row.position}</Table.Td>
              <Table.Td>
                <RefLink resource="teams" id={row.teamId} />
              </Table.Td>
              <Table.Td>{row.played}</Table.Td>
              <Table.Td>{row.won}</Table.Td>
              <Table.Td>{row.drawn}</Table.Td>
              <Table.Td>{row.lost}</Table.Td>
              <Table.Td>
                {row.goalsFor}:{row.goalsAgainst}
              </Table.Td>
              <Table.Td>{row.goalDifference > 0 ? `+${row.goalDifference}` : row.goalDifference}</Table.Td>
              <Table.Td fw={700}>{row.points}</Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
      <Text size="xs" c="dimmed" mt="xs">
        Tylko mecze zakończone. 3 pkt za zwycięstwo, 1 za remis. Równy dorobek oznacza wspólną pozycję.
      </Text>
    </Table.ScrollContainer>
  );
}

function TopScorersTable({ path }: { path: string }) {
  const scorers = useApiQuery<Items<TopScorer>>(path);
  if (scorers.isLoading) return <LoadingState />;
  if (scorers.isError) return <ErrorState error={scorers.error} onRetry={() => scorers.refetch()} />;
  if (!scorers.data?.items.length) return <EmptyState>Brak bramek w zakończonych meczach.</EmptyState>;
  return (
    <Table striped>
      <Table.Thead>
        <Table.Tr>
          <Table.Th>#</Table.Th>
          <Table.Th>Zawodnik</Table.Th>
          <Table.Th>Bramki</Table.Th>
        </Table.Tr>
      </Table.Thead>
      <Table.Tbody>
        {scorers.data.items.map((row) => (
          <Table.Tr key={row.playerId}>
            <Table.Td>{row.position}</Table.Td>
            <Table.Td>
              <RefLink resource="players" id={row.playerId} />
            </Table.Td>
            <Table.Td fw={700}>{row.goals}</Table.Td>
          </Table.Tr>
        ))}
      </Table.Tbody>
    </Table>
  );
}

function LeagueMatches({ leagueId }: { leagueId: string }) {
  const db = useDatabase();
  const matches = useApiQuery<Page<Match>>('/matches', { leagueId, pageSize: 100, sort: 'gameDate' });
  if (matches.isLoading) return <LoadingState />;
  if (matches.isError) return <ErrorState error={matches.error} onRetry={() => matches.refetch()} />;
  return (
    <Stack>
      <Group justify="flex-end">
        <Button component={Link} to={`/${db.key}/matches/new`} leftSection={<IconPlus size={16} />}>
          Dodaj mecz
        </Button>
      </Group>
      {!matches.data?.items.length ? (
        <EmptyState>Brak meczów w tej edycji.</EmptyState>
      ) : (
        <Table striped highlightOnHover>
          <Table.Tbody>
            {matches.data.items.map((match) => (
              <Table.Tr key={match.id}>
                <Table.Td>
                  <Link to={`/${db.key}/matches/${match.id}`}>{formatDateTime(match.gameDate)}</Link>
                </Table.Td>
                <Table.Td>
                  <RefLink path={`/leagues/${leagueId}/rounds/${match.roundId}`} id={match.roundId} />
                </Table.Td>
                <Table.Td ta="right">
                  <RefLink resource="teams" id={match.hostTeamId} />
                </Table.Td>
                <Table.Td ta="center">
                  <MatchScore match={match} />
                </Table.Td>
                <Table.Td>
                  <RefLink resource="teams" id={match.guestTeamId} />
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      )}
    </Stack>
  );
}

function LeagueTeams({ path }: { path: string }) {
  const teams = useApiQuery<Items<Entity>>(path);
  const mutation = useApiMutation();
  const [teamId, setTeamId] = useState<string | null>(null);
  const [error, setError] = useState<string | undefined>();

  const add = async () => {
    if (!teamId) return;
    setError(undefined);
    try {
      await mutation.mutateAsync({ method: 'POST', path, body: { teamId } });
      setTeamId(null);
    } catch (e) {
      setError(errorMessage(e));
    }
  };

  return (
    <Stack>
      <Group align="flex-end">
        <div style={{ flex: 1, maxWidth: 360 }}>
          <RefSelect
            field={{ name: 'teamId', label: 'Dodaj drużynę do edycji', type: 'ref', ref: 'teams' }}
            values={{}}
            value={teamId}
            onChange={setTeamId}
            error={error}
          />
        </div>
        <Button onClick={add} disabled={!teamId} loading={mutation.isPending} leftSection={<IconPlus size={16} />}>
          Dodaj
        </Button>
      </Group>
      {teams.isLoading && <LoadingState />}
      {teams.isError && <ErrorState error={teams.error} onRetry={() => teams.refetch()} />}
      {teams.data && teams.data.items.length === 0 && <EmptyState>Ta edycja nie ma uczestników.</EmptyState>}
      {teams.data && teams.data.items.length > 0 && (
        <Table striped>
          <Table.Tbody>
            {teams.data.items.map((team) => (
              <Table.Tr key={team.id}>
                <Table.Td>
                  <RefLink resource="teams" id={team.id} />
                </Table.Td>
                <Table.Td>{String(team.city ?? '')}</Table.Td>
                <Table.Td w={50}>
                  <ActionIcon
                    variant="subtle"
                    color="red"
                    aria-label={`Usuń ${String(team.name)} z edycji`}
                    onClick={() =>
                      confirmDelete({
                        what: `${String(team.name)} z tej edycji`,
                        onConfirm: () => mutation.mutateAsync({ method: 'DELETE', path: `${path}/${team.id}` }),
                      })
                    }
                  >
                    <IconTrash size={16} />
                  </ActionIcon>
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      )}
    </Stack>
  );
}
