import type { ReactNode } from 'react';
import type { Entity } from '../api/types';
import type { Option } from './dictionaries';

export type ResourceKey =
  | 'countries'
  | 'competitions'
  | 'seasons'
  | 'leagues'
  | 'stadiums'
  | 'teams'
  | 'players'
  | 'coaches'
  | 'referees'
  | 'matches';

export type FormValues = Record<string, unknown>;

export type FieldType =
  | 'text'
  | 'textarea'
  | 'number'
  | 'date'
  | 'datetime'
  | 'select'
  | 'ref'
  | 'refs'
  | 'money'
  | 'checkbox';

export interface FieldDef {
  name: string;
  label: string;
  type: FieldType;
  /** Wartość musi być podana (null niedozwolony). */
  required?: boolean;
  maxLength?: number;
  min?: number;
  max?: number;
  pattern?: { value: RegExp; message: string };
  upperCase?: boolean;
  notFuture?: boolean;
  description?: string;
  /** Opcje pola select. */
  options?: Option[];
  /** Opcje zależne od innych pól formularza. */
  dynamicOptions?: (values: FormValues) => Option[];
  /** Zasób, na który wskazuje pole ref/refs (etykieta, link, wyszukiwanie). */
  ref?: ResourceKey;
  /** Lista opcji z endpointu zwracającego {items}, np. kolejki wybranej ligi. */
  optionsPath?: (values: FormValues) => string | null;
  /** Adres pojedynczego rekordu dla pól bez zasobu głównego (np. kolejka w lidze). */
  itemPath?: (values: FormValues) => string | null;
  /** Dodatkowe filtry wyszukiwania opcji pola ref. */
  refFilter?: (values: FormValues) => Record<string, string | undefined>;
  /** Pola, których zmiana czyści to pole (np. kolejka po zmianie ligi). */
  dependsOn?: string[];
}

export interface ColumnDef {
  key: string;
  label: string;
  ref?: ResourceKey;
  render?: (row: Entity) => ReactNode;
}

export interface FilterDef {
  name: string;
  label: string;
  ref?: ResourceKey;
  options?: Option[];
}

export interface SortDef {
  value: string;
  label: string;
}

export interface ResourceDef {
  key: ResourceKey;
  path: string;
  title: string;
  singular: string;
  /** Etykieta rekordu w nagłówkach, linkach i listach wyboru. */
  label: (row: Entity) => string;
  fields: FieldDef[];
  columns: ColumnDef[];
  searchable: boolean;
  sorts: SortDef[];
  filters: FilterDef[];
}
