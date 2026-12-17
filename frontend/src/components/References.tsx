import { Anchor, Loader, MultiSelect, Select, Text } from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { useMemo, useState } from 'react';
import { Link } from 'react-router';
import { useApiQuery } from '../api/hooks';
import type { Entity, Items, Page } from '../api/types';
import { useDatabase } from '../database/useDatabase';
import { resources } from '../resources/definitions';
import type { FieldDef, FormValues, ResourceKey } from '../resources/types';
import { entityLabel, useEntityLabels } from './entityLabels';

/** Pobiera rekord wskazany identyfikatorem i pokazuje jego etykietę jako link do szczegółów. */
export function RefLink({ resource, id, path }: { resource?: ResourceKey; id: unknown; path?: string | null }) {
  const db = useDatabase().key;
  const itemPath = path ?? (resource && typeof id === 'string' ? `${resources[resource].path}/${id}` : null);
  const { data, isLoading, isError } = useApiQuery<Entity>(itemPath, undefined, { staleTime: 60_000 });
  if (id === null || id === undefined || id === '') return <Text c="dimmed">—</Text>;
  if (isLoading) return <Loader size="xs" type="dots" />;
  if (isError || !data) return <Text c="dimmed">#{String(id)} (niedostępny)</Text>;
  const label = entityLabel(data, resource);
  return resource ? (
    <Anchor component={Link} to={`/${db}/${resource}/${String(id)}`} onClick={(e) => e.stopPropagation()}>
      {label}
    </Anchor>
  ) : (
    <Text span>{label}</Text>
  );
}

interface RefSelectProps {
  field: FieldDef;
  values: FormValues;
  value: string | null;
  onChange: (value: string | null) => void;
  error?: string;
  label?: string;
  clearable?: boolean;
}

/**
 * Wybór powiązanego rekordu w wybranej bazie. Dla zasobów głównych opcje są wyszukiwane po stronie
 * serwera (parametr search), a dla list zagnieżdżonych (np. kolejki ligi) pobierane z podanej ścieżki.
 */
export function RefSelect({ field, values, value, onChange, error, label, clearable }: RefSelectProps) {
  const [search, setSearch] = useState('');
  const [debounced] = useDebouncedValue(search, 300);
  const nestedPath = field.optionsPath?.(values) ?? null;
  const resource = field.ref ? resources[field.ref] : undefined;
  const usesNested = Boolean(field.optionsPath);

  const nested = useApiQuery<Items<Entity>>(usesNested ? nestedPath : null);
  const listQuery = {
    pageSize: resource?.searchable ? 20 : 100,
    search: resource?.searchable && debounced ? debounced : undefined,
    ...(field.refFilter?.(values) ?? {}),
  };
  const paged = useApiQuery<Page<Entity>>(!usesNested && resource ? resource.path : null, listQuery);
  const selectedPath = !usesNested && resource && value ? `${resource.path}/${value}` : null;
  const selected = useApiQuery<Entity>(selectedPath, undefined, { staleTime: 60_000 });

  const data = useMemo(() => {
    const rows = usesNested ? (nested.data?.items ?? []) : (paged.data?.items ?? []);
    const options = rows.map((row) => ({ value: row.id, label: entityLabel(row, field.ref) }));
    if (selected.data && !options.some((o) => o.value === selected.data.id)) {
      options.unshift({ value: selected.data.id, label: entityLabel(selected.data, field.ref) });
    }
    return options;
  }, [usesNested, nested.data, paged.data, selected.data, field.ref]);

  const loading = nested.isFetching || paged.isFetching;
  const disabled = usesNested && nestedPath === null;
  return (
    <Select
      label={label ?? field.label}
      withAsterisk={field.required}
      placeholder={disabled ? 'Najpierw wybierz pole nadrzędne' : 'Wybierz…'}
      data={data}
      value={value}
      onChange={onChange}
      searchable
      searchValue={search}
      onSearchChange={setSearch}
      // Przy wyszukiwaniu po stronie serwera lista opcji jest już przefiltrowana.
      filter={usesNested || !resource?.searchable ? undefined : ({ options }) => options}
      nothingFoundMessage={loading ? 'Wczytywanie…' : 'Brak wyników'}
      rightSection={loading ? <Loader size="xs" /> : undefined}
      clearable={clearable ?? !field.required}
      disabled={disabled}
      error={error}
      description={field.description}
    />
  );
}

interface RefMultiSelectProps {
  field: FieldDef;
  value: string[];
  onChange: (value: string[]) => void;
  error?: string;
}

export function RefMultiSelect({ field, value, onChange, error }: RefMultiSelectProps) {
  const resource = resources[field.ref!];
  const [search, setSearch] = useState('');
  const [debounced] = useDebouncedValue(search, 300);
  const paged = useApiQuery<Page<Entity>>(resource.path, { pageSize: 20, search: debounced || undefined });
  const labels = useEntityLabels(field.ref!, value);
  const data = useMemo(() => {
    const options = (paged.data?.items ?? []).map((row) => ({ value: row.id, label: resource.label(row) }));
    for (const id of value) if (!options.some((o) => o.value === id)) options.push({ value: id, label: labels[id] ?? id });
    return options;
  }, [paged.data, value, labels, resource]);

  return (
    <MultiSelect
      label={field.label}
      data={data}
      value={value}
      onChange={onChange}
      searchable
      searchValue={search}
      onSearchChange={setSearch}
      filter={({ options }) => options}
      placeholder="Wyszukaj…"
      nothingFoundMessage={paged.isFetching ? 'Wczytywanie…' : 'Brak wyników'}
      clearable
      error={error}
    />
  );
}
