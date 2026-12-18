import { apiBase, findDatabase } from '../config/runtimeConfig';

/** Błąd w formacie kontraktu: code, message, errors (+ status HTTP). */
export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly errors: Record<string, string[]>;

  constructor(status: number, code: string, message: string, errors: Record<string, string[]> = {}) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.errors = errors;
  }

  get isNetwork(): boolean {
    return this.status === 0;
  }
}

const REQUEST_TIMEOUT_MS = 15_000;

const fallbackMessages: Record<number, string> = {
  0: 'Brak połączenia z serwisem wybranej bazy.',
  400: 'Sprawdź wprowadzone dane.',
  401: 'Brak ważnego uwierzytelnienia.',
  403: 'Nie masz uprawnień do tej operacji.',
  404: 'Nie istnieje w wybranej bazie.',
  409: 'Operacja jest sprzeczna z istniejącymi danymi.',
  503: 'Baza jest chwilowo niedostępna.',
};

export interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE';
  body?: unknown;
  query?: Record<string, string | number | undefined | null>;
  signal?: AbortSignal;
}

/**
 * Wykonuje żądanie do konkretnej bazy. Baza jest argumentem wywołania, a nie stanem globalnym:
 * operacja rozpoczęta w jednej bazie nie przenosi się do innej po przełączeniu.
 */
export async function apiRequest<T>(dbKey: string, path: string, options: RequestOptions = {}): Promise<T> {
  const db = findDatabase(dbKey);
  if (!db) throw new ApiError(0, 'unknown_database', `Nieznana baza: ${dbKey}.`);

  const url = new URL(`${apiBase(db)}${path}`, window.location.origin);
  for (const [name, value] of Object.entries(options.query ?? {})) {
    if (value !== undefined && value !== null && value !== '') url.searchParams.set(name, String(value));
  }

  const timeout = AbortSignal.timeout(REQUEST_TIMEOUT_MS);
  const signal = options.signal ? AbortSignal.any([options.signal, timeout]) : timeout;

  let response: Response;
  try {
    response = await fetch(url, {
      method: options.method ?? 'GET',
      headers: {
        Accept: 'application/json',
        ...(options.body !== undefined ? { 'Content-Type': 'application/json' } : {}),
      },
      body: options.body !== undefined ? JSON.stringify(options.body) : undefined,
      credentials: 'include',
      signal,
    });
  } catch (error) {
    if (options.signal?.aborted) throw error; // anulowanie przez wywołującego, np. zmiana bazy
    throw new ApiError(0, 'network_error', fallbackMessages[0]!);
  }

  if (response.status === 204) return undefined as T;
  const payload = await readJson(response);
  if (response.ok) return payload as T;

  const body = (payload ?? {}) as Partial<{ code: string; message: string; errors: Record<string, string[]> }>;
  throw new ApiError(
    response.status,
    body.code ?? `http_${response.status}`,
    body.message ?? fallbackMessages[response.status] ?? 'Wystąpił nieoczekiwany błąd serwera.',
    body.errors ?? {},
  );
}

async function readJson(response: Response): Promise<unknown> {
  const text = await response.text();
  if (!text) return null;
  try {
    return JSON.parse(text);
  } catch {
    return null;
  }
}

export function errorMessage(error: unknown): string {
  if (error instanceof ApiError) return error.message;
  if (error instanceof Error) return error.message;
  return 'Wystąpił nieoczekiwany błąd.';
}
