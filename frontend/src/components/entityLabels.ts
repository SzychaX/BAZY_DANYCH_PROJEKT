import { useQueries } from '@tanstack/react-query';
import { queryKey } from '../api/hooks';
import { apiRequest } from '../api/http';
import type { Entity } from '../api/types';
import { useDatabase } from '../database/useDatabase';
import { resources } from '../resources/definitions';
import type { ResourceKey } from '../resources/types';

/** Etykieta rekordu dla pola: z definicji zasobu albo (dla kolejek) z numeru. */
export function entityLabel(row: Entity, resource?: ResourceKey): string {
  if (resource) return resources[resource].label(row);
  if (row.number !== undefined) return `Kolejka ${row.number}`;
  return String(row.name ?? row.id);
}

/** Etykiety wielu rekordów naraz (np. nazwiska zawodników w składzie). */
export function useEntityLabels(resource: ResourceKey, ids: string[]): Record<string, string> {
  const db = useDatabase().key;
  const unique = [...new Set(ids)];
  const results = useQueries({
    queries: unique.map((id) => {
      const path = `${resources[resource].path}/${id}`;
      return {
        queryKey: queryKey(db, path),
        queryFn: ({ signal }: { signal: AbortSignal }) => apiRequest<Entity>(db, path, { signal }),
        staleTime: 60_000,
      };
    }),
  });
  return Object.fromEntries(
    unique.map((id, i) => {
      const row = results[i]?.data;
      return [id, row ? entityLabel(row, resource) : `#${id}`];
    }),
  );
}
