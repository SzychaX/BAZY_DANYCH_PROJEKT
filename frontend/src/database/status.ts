import { useServiceInfo } from '../api/hooks';
import type { DatabaseConfig } from '../config/runtimeConfig';

export type DatabaseState = 'loading' | 'online' | 'offline' | 'mismatch';

export interface DatabaseStatus {
  state: DatabaseState;
  detail?: string;
}

/**
 * Stan serwisu bazy na podstawie GET /api/v1/info. Odpowiedź z inną nazwą bazy oznacza błędną
 * konfigurację bramki: wtedy blokujemy zapis, żeby nie zmieniać danych w niewłaściwej bazie.
 */
export function useDatabaseStatus(db: DatabaseConfig): DatabaseStatus {
  const info = useServiceInfo(db.key);
  if (info.isLoading) return { state: 'loading' };
  if (info.isError || !info.data) return { state: 'offline', detail: 'Serwis nie odpowiada lub nie implementuje kontraktu v1.' };
  if (info.data.database !== db.key) {
    return { state: 'mismatch', detail: `Serwis zgłasza bazę „${info.data.database}”.` };
  }
  return { state: 'online' };
}

export const statusColor: Record<DatabaseState, string> = {
  loading: 'gray',
  online: 'green',
  offline: 'red',
  mismatch: 'orange',
};

export const statusLabel: Record<DatabaseState, string> = {
  loading: 'sprawdzanie…',
  online: 'dostępna',
  offline: 'niedostępna',
  mismatch: 'niezgodna',
};
