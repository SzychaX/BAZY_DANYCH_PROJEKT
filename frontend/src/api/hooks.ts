import {
  useMutation,
  useQuery,
  useQueryClient,
  type UseQueryOptions,
} from '@tanstack/react-query';
import { useDatabase } from '../database/useDatabase';
import { apiRequest, type RequestOptions } from './http';
import type { ServiceInfo } from './types';

type Query = RequestOptions['query'];

/** Klucz cache zaczyna się od bazy, więc dane różnych baz nigdy się nie mieszają. */
export function queryKey(db: string, path: string, query?: Query): unknown[] {
  return [db, ...path.split('/').filter(Boolean), query ?? {}];
}

export function useApiQuery<T>(
  path: string | null,
  query?: Query,
  options?: Omit<UseQueryOptions<T>, 'queryKey' | 'queryFn' | 'enabled'> & { enabled?: boolean },
) {
  const db = useDatabase().key;
  return useQuery<T>({
    ...options,
    queryKey: queryKey(db, path ?? '', query),
    queryFn: ({ signal }) => apiRequest<T>(db, path!, { query, signal }),
    enabled: path !== null && (options?.enabled ?? true),
  });
}

interface MutationVariables {
  method: 'POST' | 'PUT' | 'DELETE';
  path: string;
  body?: unknown;
}

/**
 * Zapis do bazy, w której otwarto ekran. Baza jest ustalana przy renderowaniu komponentu,
 * a adres żądania przy jego starcie, więc rozpoczęta operacja kończy się w tej samej bazie.
 * Po sukcesie odświeżamy dane tej bazy, bo wyniki, tabele i statystyki zależą od wielu zasobów.
 */
export function useApiMutation<T = unknown>() {
  const db = useDatabase().key;
  const queryClient = useQueryClient();
  return useMutation<T, Error, MutationVariables>({
    mutationFn: ({ method, path, body }) => apiRequest<T>(db, path, { method, body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: [db] }),
  });
}

/** Stan serwisu bazy (GET /info), wykorzystywany przez przełącznik i baner ostrzeżeń. */
export function useServiceInfo(dbKey: string) {
  return useQuery<ServiceInfo>({
    queryKey: ['service-info', dbKey],
    queryFn: ({ signal }) => apiRequest<ServiceInfo>(dbKey, '/info', { signal }),
    refetchInterval: 30_000,
    retry: false,
  });
}
