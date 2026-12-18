import type { FieldValues, UseFormSetError } from 'react-hook-form';
import { ApiError } from '../api/http';
import type { Entity } from '../api/types';
import type { FieldDef, FormValues } from '../resources/types';
import { isoToLocal, localToIso } from '../utils/format';

/** Wartości formularza z rekordu API (lub puste dla nowego rekordu). */
export function toFormValues(fields: FieldDef[], record?: Entity | null): FormValues {
  return Object.fromEntries(
    fields.map((f) => {
      const value = record?.[f.name];
      switch (f.type) {
        case 'refs':
          return [f.name, Array.isArray(value) ? value : []];
        case 'checkbox':
          return [f.name, Boolean(value)];
        case 'datetime':
          return [f.name, typeof value === 'string' ? isoToLocal(value) : null];
        case 'number':
          return [f.name, typeof value === 'number' ? value : ''];
        case 'text':
        case 'textarea':
        case 'money':
          return [f.name, typeof value === 'string' ? value : ''];
        default:
          return [f.name, value ?? null];
      }
    }),
  );
}

/**
 * Treść żądania POST/PUT: kontrakt wymaga wszystkich pól, a puste pola opcjonalne wysyłamy jako null.
 * Kwoty pozostają łańcuchami, żeby nie tracić precyzji.
 */
export function toPayload(fields: FieldDef[], values: FormValues): Record<string, unknown> {
  return Object.fromEntries(
    fields.map((f) => {
      const value = values[f.name];
      switch (f.type) {
        case 'number':
          return [f.name, value === '' || value === null || value === undefined ? null : Number(value)];
        case 'datetime':
          return [f.name, typeof value === 'string' && value ? localToIso(value) : null];
        case 'checkbox':
          return [f.name, Boolean(value)];
        case 'refs':
          return [f.name, Array.isArray(value) ? value : []];
        case 'textarea':
          return [f.name, typeof value === 'string' ? value.trim() : ''];
        case 'text':
        case 'money': {
          const text = typeof value === 'string' ? value.trim() : '';
          return [f.name, text === '' ? (f.type === 'money' ? null : '') : f.upperCase ? text.toUpperCase() : text];
        }
        default:
          return [f.name, value === '' || value === undefined ? null : value];
      }
    }),
  );
}

/** Błędy pól z odpowiedzi 400/409 trafiają pod odpowiednie pola, pozostałe zwraca jako listę. */
export function applyServerErrors<T extends FieldValues>(
  error: unknown,
  fields: FieldDef[],
  setError: UseFormSetError<T>,
  aliases: Record<string, string> = {},
): string[] {
  if (!(error instanceof ApiError)) return [];
  const unmatched: string[] = [];
  for (const [key, messages] of Object.entries(error.errors)) {
    const name = aliases[key] ?? key;
    if (fields.some((f) => f.name === name)) {
      setError(name as never, { type: 'server', message: messages.join(' ') });
    } else {
      unmatched.push(...messages);
    }
  }
  return unmatched;
}
