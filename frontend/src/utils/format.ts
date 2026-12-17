import dayjs from 'dayjs';
import type { MatchTime } from '../api/types';

/** Data bez czasu z API (YYYY-MM-DD) w zapisie polskim. */
export function formatDate(value: unknown): string {
  if (typeof value !== 'string' || !value) return '—';
  const [year, month, day] = value.split('-');
  return `${day}.${month}.${year}`;
}

/** Data z godziną (ISO 8601 ze strefą) w czasie lokalnym przeglądarki. */
export function formatDateTime(value: unknown): string {
  if (typeof value !== 'string' || !value) return '—';
  const date = dayjs(value);
  return date.isValid() ? date.format('DD.MM.YYYY HH:mm') : value;
}

export function formatMoney(amount: unknown, currency: unknown): string {
  if (typeof amount !== 'string') return '—';
  const [whole = '0', fraction = '00'] = amount.split('.');
  const grouped = whole.replace(/\B(?=(\d{3})+(?!\d))/g, ' ');
  return `${grouped},${fraction} ${typeof currency === 'string' ? currency : ''}`.trim();
}

export function formatMatchTime(time: MatchTime | undefined | null): string {
  if (!time) return '—';
  return time.added > 0 ? `${time.minute}+${time.added}'` : `${time.minute}'`;
}

/** Wartość pola datetime formularza (czas lokalny) → ISO 8601 w UTC dla API. */
export function localToIso(value: string): string {
  return dayjs(value).toISOString().replace('.000Z', 'Z');
}

/** ISO 8601 z API → wartość pola datetime formularza (czas lokalny). */
export function isoToLocal(value: string): string {
  return dayjs(value).format('YYYY-MM-DD HH:mm:ss');
}

export function personName(row: Record<string, unknown>): string {
  return [row.firstName, row.lastName].filter((part) => typeof part === 'string' && part).join(' ');
}
