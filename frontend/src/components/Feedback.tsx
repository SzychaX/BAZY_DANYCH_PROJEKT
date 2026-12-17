import { Alert, Button, Center, Group, Loader, Stack, Text, Title } from '@mantine/core';
import { IconAlertTriangle, IconDatabaseOff } from '@tabler/icons-react';
import type { ReactNode } from 'react';
import { ApiError, errorMessage } from '../api/http';

/** Komunikat błędu zapytania z możliwością ponowienia. 404 oznacza brak rekordu w wybranej bazie. */
export function ErrorState({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  const api = error instanceof ApiError ? error : null;
  const title =
    api?.status === 404
      ? 'Nie znaleziono w wybranej bazie'
      : api?.status === 503 || api?.isNetwork
        ? 'Baza jest niedostępna'
        : 'Nie udało się wczytać danych';
  return (
    <Alert
      color={api?.status === 404 ? 'yellow' : 'red'}
      title={title}
      icon={api?.status === 503 || api?.isNetwork ? <IconDatabaseOff size={18} /> : <IconAlertTriangle size={18} />}
      role="alert"
    >
      <Stack gap="xs" align="flex-start">
        <Text size="sm">{errorMessage(error)}</Text>
        {onRetry && api?.status !== 404 && (
          <Button size="xs" variant="light" onClick={onRetry}>
            Spróbuj ponownie
          </Button>
        )}
      </Stack>
    </Alert>
  );
}

export function LoadingState({ label = 'Wczytywanie…' }: { label?: string }) {
  return (
    <Center py="xl" aria-busy="true">
      <Group gap="sm">
        <Loader size="sm" />
        <Text c="dimmed">{label}</Text>
      </Group>
    </Center>
  );
}

export function EmptyState({ children }: { children: ReactNode }) {
  return (
    <Center py="xl">
      <Text c="dimmed">{children}</Text>
    </Center>
  );
}

export function PageHeader({ title, actions, children }: { title: ReactNode; actions?: ReactNode; children?: ReactNode }) {
  return (
    <Group justify="space-between" align="flex-start" mb="md" wrap="wrap">
      <Stack gap={4}>
        <Title order={2}>{title}</Title>
        {children}
      </Stack>
      {actions && <Group>{actions}</Group>}
    </Group>
  );
}
