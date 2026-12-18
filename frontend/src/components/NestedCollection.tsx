import { ActionIcon, Button, Group, Modal, Stack, Table, Text, Tooltip } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { IconPencil, IconPlus, IconTrash } from '@tabler/icons-react';
import { useState, type ReactNode } from 'react';
import { useApiMutation, useApiQuery } from '../api/hooks';
import type { Entity, Items } from '../api/types';
import type { FieldDef, FormValues } from '../resources/types';
import { confirmDelete } from './confirmDelete';
import { EntityForm } from './EntityForm';
import { EmptyState, ErrorState, LoadingState } from './Feedback';
import { toFormValues, toPayload } from './formValues';

export interface NestedColumn {
  label: string;
  render: (row: Entity) => ReactNode;
}

export interface NestedCollectionProps {
  /** Ścieżka kolekcji, np. /players/1/contracts. */
  path: string;
  singular: string;
  fields: FieldDef[];
  columns: NestedColumn[];
  /** Własne mapowanie rekordu na formularz i formularza na żądanie (np. pole time). */
  toValues?: (row: Entity | null) => FormValues;
  toBody?: (values: FormValues) => unknown;
  errorAliases?: Record<string, string>;
  emptyText?: string;
  canEdit?: boolean;
  addDisabledReason?: string;
}

/** Lista rekordów zagnieżdżonych ({items}) z dodawaniem, edycją i usuwaniem w oknie dialogowym. */
export function NestedCollection({
  path,
  singular,
  fields,
  columns,
  toValues,
  toBody,
  errorAliases,
  emptyText = 'Brak zapisanych danych.',
  canEdit = true,
  addDisabledReason,
}: NestedCollectionProps) {
  const query = useApiQuery<Items<Entity>>(path);
  const mutation = useApiMutation<Entity>();
  const [editing, setEditing] = useState<Entity | null | undefined>(undefined);

  const open = editing !== undefined;
  const values = toValues ? toValues(editing ?? null) : toFormValues(fields, editing);
  const body = (v: FormValues) => (toBody ? toBody(v) : toPayload(fields, v));

  const save = async (v: FormValues) => {
    if (editing) await mutation.mutateAsync({ method: 'PUT', path: `${path}/${editing.id}`, body: body(v) });
    else await mutation.mutateAsync({ method: 'POST', path, body: body(v) });
    notifications.show({ color: 'green', message: 'Zapisano.' });
    setEditing(undefined);
  };

  return (
    <Stack>
      <Group justify="flex-end">
        <Tooltip label={addDisabledReason} disabled={!addDisabledReason}>
          <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing(null)} disabled={Boolean(addDisabledReason)}>
            Dodaj: {singular.toLowerCase()}
          </Button>
        </Tooltip>
      </Group>

      {query.isLoading && <LoadingState />}
      {query.isError && <ErrorState error={query.error} onRetry={() => query.refetch()} />}
      {query.data && query.data.items.length === 0 && <EmptyState>{emptyText}</EmptyState>}
      {query.data && query.data.items.length > 0 && (
        <Table.ScrollContainer minWidth={600}>
          <Table striped highlightOnHover>
            <Table.Thead>
              <Table.Tr>
                {columns.map((c) => (
                  <Table.Th key={c.label}>{c.label}</Table.Th>
                ))}
                <Table.Th w={90} aria-label="Akcje" />
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {query.data.items.map((row) => (
                <Table.Tr key={row.id}>
                  {columns.map((c) => (
                    <Table.Td key={c.label}>{c.render(row)}</Table.Td>
                  ))}
                  <Table.Td>
                    <Group gap={4} wrap="nowrap">
                      {canEdit && (
                        <ActionIcon variant="subtle" aria-label="Edytuj" onClick={() => setEditing(row)}>
                          <IconPencil size={16} />
                        </ActionIcon>
                      )}
                      <ActionIcon
                        variant="subtle"
                        color="red"
                        aria-label="Usuń"
                        onClick={() =>
                          confirmDelete({
                            what: singular,
                            onConfirm: () => mutation.mutateAsync({ method: 'DELETE', path: `${path}/${row.id}` }),
                          })
                        }
                      >
                        <IconTrash size={16} />
                      </ActionIcon>
                    </Group>
                  </Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      )}

      <Modal opened={open} onClose={() => setEditing(undefined)} title={editing ? `Edycja: ${singular.toLowerCase()}` : `Nowy rekord: ${singular.toLowerCase()}`} size="lg">
        {open && (
          <EntityForm
            key={editing?.id ?? 'new'}
            fields={fields}
            initialValues={values}
            submitLabel="Zapisz"
            onSubmit={save}
            onCancel={() => setEditing(undefined)}
            errorAliases={errorAliases}
          />
        )}
      </Modal>
      {!canEdit && <Text size="xs" c="dimmed">Rekordy można dodawać i usuwać.</Text>}
    </Stack>
  );
}
