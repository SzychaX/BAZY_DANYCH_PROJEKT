import { Stack, Text } from '@mantine/core';
import type { ReactNode } from 'react';
import type { Entity } from '../api/types';
import { optionLabel } from '../resources/dictionaries';
import type { FieldDef } from '../resources/types';
import { formatDate, formatDateTime } from '../utils/format';
import { RefLink } from './References';

export function displayValue(field: FieldDef, record: Entity): ReactNode {
  const value = record[field.name];
  if (field.type === 'ref') {
    return <RefLink resource={field.ref} id={value} path={field.itemPath?.(record) ?? undefined} />;
  }
  if (field.type === 'refs') {
    const ids = Array.isArray(value) ? (value as string[]) : [];
    return ids.length === 0 ? (
      <Text c="dimmed">—</Text>
    ) : (
      <Stack gap={2}>
        {ids.map((refId) => (
          <RefLink key={refId} resource={field.ref} id={refId} />
        ))}
      </Stack>
    );
  }
  if (value === null || value === undefined || value === '') return <Text c="dimmed">—</Text>;
  switch (field.type) {
    case 'date':
      return formatDate(value);
    case 'datetime':
      return formatDateTime(value);
    case 'select':
      return optionLabel(field.options ?? [], value);
    case 'checkbox':
      return value ? 'Tak' : 'Nie';
    default:
      return String(value);
  }
}
