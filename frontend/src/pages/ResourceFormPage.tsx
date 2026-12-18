import { Alert, Anchor, Badge, Card, Group, Stack, Text } from '@mantine/core';
import { modals } from '@mantine/modals';
import { notifications } from '@mantine/notifications';
import { IconArrowLeft } from '@tabler/icons-react';
import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useBlocker, useNavigate, useParams } from 'react-router';
import { useApiMutation, useApiQuery } from '../api/hooks';
import type { Entity } from '../api/types';
import { EntityForm } from '../components/EntityForm';
import { toFormValues, toPayload } from '../components/formValues';
import { ErrorState, LoadingState, PageHeader } from '../components/Feedback';
import { useDatabase } from '../database/useDatabase';
import { useDatabaseStatus } from '../database/status';
import { getResource } from '../resources/definitions';
import type { FormValues, ResourceDef } from '../resources/types';
import { NotFoundPage } from './NotFoundPage';

export function ResourceFormPage() {
  const { resource: key, id } = useParams();
  const resource = getResource(key);
  return resource ? <ResourceForm key={`${resource.key}/${id ?? 'new'}`} resource={resource} id={id} /> : <NotFoundPage />;
}

function ResourceForm({ resource, id }: { resource: ResourceDef; id?: string }) {
  const db = useDatabase();
  const status = useDatabaseStatus(db);
  const navigate = useNavigate();
  const isEdit = Boolean(id);
  // Formularz edycji zawsze pobiera aktualną wersję rekordu (kontrakt, sekcja 6).
  const item = useApiQuery<Entity>(isEdit ? `${resource.path}/${id}` : null, undefined, {
    staleTime: 0,
    refetchOnWindowFocus: false,
  });
  const mutation = useApiMutation<Entity>();
  const [dirty, setDirty] = useState(false);
  // Ref, a nie stan: nawigacja po zapisie następuje w tym samym takcie co oznaczenie zapisu.
  const saved = useRef(false);

  const blocker = useBlocker(
    ({ currentLocation, nextLocation }) => dirty && !saved.current && currentLocation.pathname !== nextLocation.pathname,
  );
  useEffect(() => {
    if (blocker.state !== 'blocked') return;
    modals.openConfirmModal({
      title: 'Porzucić zmiany?',
      children: <Text size="sm">Formularz zawiera niezapisane zmiany. Zmiana bazy lub ekranu je odrzuci.</Text>,
      labels: { confirm: 'Porzuć zmiany', cancel: 'Zostań' },
      confirmProps: { color: 'red' },
      onConfirm: () => blocker.proceed(),
      onCancel: () => blocker.reset(),
    });
  }, [blocker]);

  const submit = async (values: FormValues) => {
    const body = toPayload(resource.fields, values);
    const result = isEdit
      ? await mutation.mutateAsync({ method: 'PUT', path: `${resource.path}/${id}`, body })
      : await mutation.mutateAsync({ method: 'POST', path: resource.path, body });
    saved.current = true;
    notifications.show({ color: 'green', message: isEdit ? 'Zapisano zmiany.' : 'Dodano rekord.' });
    navigate(`/${db.key}/${resource.key}/${result.id}`, { replace: true });
  };
  const onDirtyChange = useCallback((value: boolean) => setDirty(value), []);

  const writeBlocked = status.state === 'mismatch';
  return (
    <Stack maw={960}>
      <Anchor component={Link} to={isEdit ? `/${db.key}/${resource.key}/${id}` : `/${db.key}/${resource.key}`} size="sm">
        <Group gap={4}>
          <IconArrowLeft size={14} /> Wróć
        </Group>
      </Anchor>
      <PageHeader title={isEdit ? `Edycja: ${resource.singular.toLowerCase()}` : `Nowy rekord: ${resource.singular.toLowerCase()}`}>
        <Group gap="xs">
          <Text size="sm" c="dimmed">
            Zapis do bazy:
          </Text>
          <Badge variant="light">{db.label}</Badge>
        </Group>
      </PageHeader>
      {writeBlocked && (
        <Alert color="red" title="Zapis zablokowany">
          Serwis pod adresem tej bazy zgłasza inną bazę. Sprawdź konfigurację bramki.
        </Alert>
      )}
      {isEdit && item.isLoading && <LoadingState />}
      {isEdit && item.isError && <ErrorState error={item.error} onRetry={() => item.refetch()} />}
      {(!isEdit || item.data) && (
        <Card withBorder>
          <EntityForm
            fields={resource.fields}
            initialValues={toFormValues(resource.fields, item.data)}
            submitLabel={isEdit ? 'Zapisz zmiany' : 'Dodaj'}
            onSubmit={submit}
            onCancel={() => navigate(-1)}
            onDirtyChange={onDirtyChange}
            disabled={writeBlocked}
          />
        </Card>
      )}
    </Stack>
  );
}
