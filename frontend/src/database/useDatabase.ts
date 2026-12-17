import { useParams } from 'react-router';
import { findDatabase, type DatabaseConfig } from '../config/runtimeConfig';

/**
 * Wybrana baza pochodzi z adresu (/:db/...). Dzięki temu każdy ekran wie, z którą bazą pracuje,
 * a link zawsze prowadzi do tej samej bazy.
 */
export function useDatabase(): DatabaseConfig {
  const { db } = useParams();
  const config = findDatabase(db);
  if (!config) throw new Error(`Nieznana baza: ${db}`);
  return config;
}
