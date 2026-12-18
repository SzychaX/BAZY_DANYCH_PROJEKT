import { ActionIcon, Button, Group, Pagination, Select, Stack, Table, Text, TextInput, Tooltip } from '@mantine/core';
import { useDebouncedCallback } from '@mantine/hooks';
import { IconPlus, IconSearch, IconSortAscending, IconSortDescending } from '@tabler/icons-react';
import { useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router';
import { useApiQuery } from '../api/hooks';
import type { Entity, Page } from '../api/types';
import { EmptyState, ErrorState, LoadingState, PageHeader } from '../components/Feedback';
import { RefLink, RefSelect } from '../components/References';
import { useDatabase } from '../database/useDatabase';
import { getResource } from '../resources/definitions';
import type { ResourceDef } from '../resources/types';
import { NotFoundPage } from './NotFoundPage';

const PAGE_SIZE = 20;

export function ResourceListPage() {
  const resource = getResource(useParams().resource);
  // Klucz zasobu resetuje stan wyszukiwarki przy przejściu między listami.
  return resource ? <ResourceList key={resource.key} resource={resource} /> : <NotFoundPage />;
}

function ResourceList({ resource }: { resource: ResourceDef }) {
  const db = useDatabase();
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const [searchText, setSearchText] = useState(params.get('search') ?? '');

  // Parametry listy są w adresie: odświeżenie strony i link zachowują widok.
  const page = Math.max(1, Number(params.get('page') ?? 1) || 1);
  const sort = params.get('sort') ?? resource.sorts[0]!.value;
  const direction = params.get('direction') === 'desc' ? 'desc' : 'asc';
  const filters = Object.fromEntries(resource.filters.map((f) => [f.name, params.get(f.name) ?? undefined]));
  const query = {
    page,
    pageSize: PAGE_SIZE,
    sort,
    direction,
    search: params.get('search') ?? undefined,
    ...filters,
  };
  const list = useApiQuery<Page<Entity>>(resource.path, query, { placeholderData: (previous) => previous });

  const update = (changes: Record<string, string | null>, resetPage = true) => {
    const next = new URLSearchParams(params);
    for (const [name, value] of Object.entries(changes)) {
      if (value === null || value === '') next.delete(name);
      else next.set(name, value);
    }
    if (resetPage) next.delete('page');
    setParams(next, { replace: true });
  };
  const applySearch = useDebouncedCallback((value: string) => update({ search: value.trim() || null }), 350);

  const totalPages = list.data ? Math.max(1, Math.ceil(list.data.total / list.data.pageSize)) : 1;

  return (
    <Stack>
      <PageHeader
        title={resource.title}
        actions={
          <Button component={Link} to={`/${db.key}/${resource.key}/new`} leftSection={<IconPlus size={16} />}>
            Dodaj
          </Button>
        }
      >
        {list.data && (
          <Text c="dimmed" size="sm">
            Wyników: {list.data.total}
          </Text>
        )}
      </PageHeader>

      <Group align="flex-end" wrap="wrap">
        {resource.searchable && (
          <TextInput
            label="Szukaj"
            placeholder="Fragment tekstu"
            leftSection={<IconSearch size={16} />}
            value={searchText}
            onChange={(e) => {
              setSearchText(e.currentTarget.value);
              applySearch(e.currentTarget.value);
            }}
            w={240}
          />
        )}
        {resource.filters.map((filter) =>
          filter.ref ? (
            <div key={filter.name} style={{ width: 220 }}>
              <RefSelect
                field={{ name: filter.name, label: filter.label, type: 'ref', ref: filter.ref }}
                values={{}}
                value={filters[filter.name] ?? null}
                onChange={(value) => update({ [filter.name]: value })}
                clearable
              />
            </div>
          ) : (
            <Select
              key={filter.name}
              label={filter.label}
              data={filter.options ?? []}
              value={filters[filter.name] ?? null}
              onChange={(value) => update({ [filter.name]: value })}
              clearable
              w={180}
            />
          ),
        )}
        <Group gap={4} align="flex-end">
          <Select
            label="Sortuj według"
            data={resource.sorts}
            value={sort}
            onChange={(value) => update({ sort: value })}
            allowDeselect={false}
            w={180}
          />
          <Tooltip label={direction === 'asc' ? 'Rosnąco' : 'Malejąco'}>
            <ActionIcon
              variant="default"
              size="lg"
              aria-label={direction === 'asc' ? 'Sortowanie rosnące, zmień na malejące' : 'Sortowanie malejące, zmień na rosnące'}
              onClick={() => update({ direction: direction === 'asc' ? 'desc' : 'asc' })}
            >
              {direction === 'asc' ? <IconSortAscending size={18} /> : <IconSortDescending size={18} />}
            </ActionIcon>
          </Tooltip>
        </Group>
      </Group>

      {list.isLoading && <LoadingState />}
      {list.isError && <ErrorState error={list.error} onRetry={() => list.refetch()} />}
      {list.data && list.data.items.length === 0 && <EmptyState>Brak rekordów spełniających kryteria.</EmptyState>}
      {list.data && list.data.items.length > 0 && (
        <Table.ScrollContainer minWidth={640}>
          <Table striped highlightOnHover style={{ opacity: list.isPlaceholderData ? 0.6 : 1 }}>
            <Table.Thead>
              <Table.Tr>
                {resource.columns.map((column) => (
                  <Table.Th key={column.key}>{column.label}</Table.Th>
                ))}
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {list.data.items.map((row) => (
                <Table.Tr
                  key={row.id}
                  style={{ cursor: 'pointer' }}
                  onClick={() => navigate(`/${db.key}/${resource.key}/${row.id}`)}
                >
                  {resource.columns.map((column, index) => (
                    <Table.Td key={column.key}>
                      {index === 0 ? (
                        <Link
                          to={`/${db.key}/${resource.key}/${row.id}`}
                          onClick={(e) => e.stopPropagation()}
                          style={{ color: 'inherit', fontWeight: 600 }}
                        >
                          {column.render ? column.render(row) : String(row[column.key] ?? '—')}
                        </Link>
                      ) : column.ref ? (
                        <RefLink resource={column.ref} id={row[column.key]} />
                      ) : column.render ? (
                        column.render(row)
                      ) : (
                        String(row[column.key] ?? '—')
                      )}
                    </Table.Td>
                  ))}
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      )}

      {list.data && totalPages > 1 && (
        <Group justify="center">
          <Pagination total={totalPages} value={page} onChange={(p) => update({ page: String(p) }, false)} />
        </Group>
      )}
    </Stack>
  );
}
