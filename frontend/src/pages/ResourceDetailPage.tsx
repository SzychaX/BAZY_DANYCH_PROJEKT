import { Anchor, Button, Card, Group, SimpleGrid, Stack, Text } from '@mantine/core';
import { IconArrowLeft, IconPencil, IconTrash } from '@tabler/icons-react';
import { Link, useNavigate, useParams } from 'react-router';
import { useApiMutation, useApiQuery } from '../api/hooks';
import type { Entity } from '../api/types';
import { confirmDelete } from '../components/confirmDelete';
import { ErrorState, LoadingState, PageHeader } from '../components/Feedback';
import { displayValue } from '../components/displayValue';
import { useDatabase } from '../database/useDatabase';
import { detailExtras } from '../features/detailExtras';
import { getResource } from '../resources/definitions';
import type { ResourceDef } from '../resources/types';
import { NotFoundPage } from './NotFoundPage';

export function ResourceDetailPage() {
  const { resource: key, id } = useParams();
  const resource = getResource(key);
  return resource && id ? <ResourceDetail key={`${resource.key}/${id}`} resource={resource} id={id} /> : <NotFoundPage />;
}

function ResourceDetail({ resource, id }: { resource: ResourceDef; id: string }) {
  const db = useDatabase();
  const navigate = useNavigate();
  const item = useApiQuery<Entity>(`${resource.path}/${id}`);
  const remove = useApiMutation();
  const Extras = detailExtras[resource.key];

  return (
    <Stack>
      <Anchor component={Link} to={`/${db.key}/${resource.key}`} size="sm">
        <Group gap={4}>
          <IconArrowLeft size={14} /> {resource.title}
        </Group>
      </Anchor>
      {item.isLoading && <LoadingState />}
      {item.isError && <ErrorState error={item.error} onRetry={() => item.refetch()} />}
      {item.data && (
        <>
          <PageHeader
            title={resource.label(item.data)}
            actions={
              <>
                <Button component={Link} to="edit" variant="default" leftSection={<IconPencil size={16} />}>
                  Edytuj
                </Button>
                <Button
                  color="red"
                  variant="light"
                  leftSection={<IconTrash size={16} />}
                  onClick={() =>
                    confirmDelete({
                      what: resource.label(item.data!),
                      onConfirm: () => remove.mutateAsync({ method: 'DELETE', path: `${resource.path}/${id}` }),
                      onDeleted: () => navigate(`/${db.key}/${resource.key}`, { replace: true }),
                    })
                  }
                >
                  Usuń
                </Button>
              </>
            }
          >
            <Text c="dimmed" size="sm">
              {resource.singular} · identyfikator {item.data.id}
            </Text>
          </PageHeader>
          <Card withBorder>
            <SimpleGrid cols={{ base: 1, sm: 2, md: 3 }} spacing="md">
              {resource.fields.map((field) => (
                <div key={field.name}>
                  <Text size="xs" c="dimmed" tt="uppercase" fw={600}>
                    {field.label}
                  </Text>
                  <div>{displayValue(field, item.data!)}</div>
                </div>
              ))}
            </SimpleGrid>
          </Card>
          {Extras && <Extras record={item.data} />}
        </>
      )}
    </Stack>
  );
}
