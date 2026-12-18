/**
 * Konfiguracja ładowana z /config.json przy starcie, więc adresy baz można zmienić bez przebudowy.
 *
 * Tryby dostępu do bazy:
 * - gateway: /db/{key}/api/v1/... na tym samym adresie co frontend (bramka lub proxy serwera deweloperskiego),
 * - direct:  {directUrl}/api/v1/... bezpośrednio do serwisu (wymaga CORS po stronie backendu),
 * - mock:    dane testowe w przeglądarce (MSW), dopóki backend nie implementuje kontraktu v1.
 */
export type DatabaseMode = 'gateway' | 'direct' | 'mock';

export interface DatabaseConfig {
  key: string;
  label: string;
  mode: DatabaseMode;
  directUrl?: string;
}

export interface RuntimeConfig {
  databases: DatabaseConfig[];
  defaultDatabase: string;
}

let current: RuntimeConfig | null = null;

export function validateConfig(value: unknown): RuntimeConfig {
  const config = value as RuntimeConfig;
  if (!config || !Array.isArray(config.databases) || config.databases.length === 0) {
    throw new Error('config.json: lista databases jest wymagana.');
  }
  for (const db of config.databases) {
    if (!db.key || !db.label || !['gateway', 'direct', 'mock'].includes(db.mode)) {
      throw new Error(`config.json: nieprawidłowy opis bazy ${JSON.stringify(db)}.`);
    }
    if (db.mode === 'direct' && !db.directUrl) throw new Error(`config.json: baza ${db.key} wymaga directUrl.`);
  }
  if (!config.databases.some((db) => db.key === config.defaultDatabase)) {
    throw new Error('config.json: defaultDatabase musi wskazywać jedną z baz.');
  }
  return config;
}

export async function loadConfig(): Promise<RuntimeConfig> {
  const response = await fetch('/config.json', { cache: 'no-store' });
  if (!response.ok) throw new Error(`Nie udało się wczytać config.json (${response.status}).`);
  current = validateConfig(await response.json());
  return current;
}

export function setConfig(config: RuntimeConfig): void {
  current = validateConfig(config);
}

export function getConfig(): RuntimeConfig {
  if (!current) throw new Error('Konfiguracja nie została wczytana.');
  return current;
}

export function findDatabase(key: string | undefined): DatabaseConfig | undefined {
  return getConfig().databases.find((db) => db.key === key);
}

/** Adres bazowy API v1 dla danej bazy. */
export function apiBase(db: DatabaseConfig): string {
  return db.mode === 'direct' ? `${db.directUrl!.replace(/\/$/, '')}/api/v1` : `/db/${db.key}/api/v1`;
}
