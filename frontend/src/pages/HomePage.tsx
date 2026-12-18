import { Badge, Card, Group, SimpleGrid, Stack, Text, Title } from '@mantine/core';
import { Link } from 'react-router';
import { useApiQuery } from '../api/hooks';
import type { Page } from '../api/types';
import { statusColor, statusLabel, useDatabaseStatus } from '../database/status';
import { useDatabase } from '../database/useDatabase';
import { resourceOrder, resources } from '../resources/definitions';
import type { ResourceKey } from '../resources/types';

function ResourceCard({ resourceKey }: { resourceKey: ResourceKey }) {
  const db = useDatabase();
  const resource = resources[resourceKey];
  const count = useApiQuery<Page<unknown>>(resource.path, { pageSize: 1 }, { retry: false });
  return (
    <Card withBorder component={Link} to={`/${db.key}/${resourceKey}`} style={{ textDecoration: 'none' }}>
      <Text fw={600}>{resource.title}</Text>
      <Text size="sm" c="dimmed">
        {count.data ? `Rekordów: ${count.data.total}` : count.isError ? 'Niedostępne' : 'Wczytywanie…'}
      </Text>
    </Card>
  );
}

export function HomePage() {
  const db = useDatabase();
  const status = useDatabaseStatus(db);
  return (
    <Stack>
      <Group>
        <Title order={2}>{db.label}</Title>
        <Badge color={statusColor[status.state]} variant="light">
          {statusLabel[status.state]}
        </Badge>
      </Group>
      <Text c="dimmed" maw={720}>
        Każda baza jest niezależnym serwisem z tym samym kontraktem API v1. Identyfikatory są lokalne dla bazy, a
        zmiana bazy nie przenosi danych.
      </Text>
      <SimpleGrid cols={{ base: 1, sm: 2, md: 3, lg: 5 }}>
        {resourceOrder.map((key) => (
          <ResourceCard key={key} resourceKey={key} />
        ))}
      </SimpleGrid>
    </Stack>
  );
}
