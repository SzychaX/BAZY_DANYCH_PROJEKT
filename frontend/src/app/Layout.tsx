import { Alert, AppShell, Burger, Group, NavLink, ScrollArea, Text, Title } from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import {
  IconBallFootball,
  IconBuildingStadium,
  IconCalendarEvent,
  IconFlag,
  IconHome,
  IconShirtSport,
  IconTrophy,
  IconUserCheck,
  IconUsers,
  IconUsersGroup,
  IconGavel,
} from '@tabler/icons-react';
import { useQueryClient } from '@tanstack/react-query';
import { Fragment, useEffect, useRef, type ReactNode } from 'react';
import { Link, Navigate, Outlet, useLocation, useParams } from 'react-router';
import { findDatabase, getConfig } from '../config/runtimeConfig';
import { DatabaseSwitcher, LAST_DATABASE_KEY } from '../database/DatabaseSwitcher';
import { useDatabaseStatus } from '../database/status';
import { useDatabase } from '../database/useDatabase';
import { resourceOrder, resources } from '../resources/definitions';
import type { ResourceKey } from '../resources/types';

const icons: Record<ResourceKey, ReactNode> = {
  matches: <IconBallFootball size={18} />,
  leagues: <IconTrophy size={18} />,
  teams: <IconUsersGroup size={18} />,
  players: <IconShirtSport size={18} />,
  coaches: <IconUserCheck size={18} />,
  referees: <IconGavel size={18} />,
  stadiums: <IconBuildingStadium size={18} />,
  competitions: <IconTrophy size={18} />,
  seasons: <IconCalendarEvent size={18} />,
  countries: <IconFlag size={18} />,
};

/** Przekierowanie z / na ostatnio używaną bazę. */
export function RootRedirect() {
  const remembered = localStorage.getItem(LAST_DATABASE_KEY);
  const key = findDatabase(remembered ?? undefined)?.key ?? getConfig().defaultDatabase;
  return <Navigate to={`/${key}`} replace />;
}

/** Sprawdza bazę z adresu. Nieznana baza prowadzi do domyślnej. */
export function DatabaseLayout() {
  const { db } = useParams();
  if (!findDatabase(db)) return <Navigate to={`/${getConfig().defaultDatabase}`} replace />;
  return <Shell />;
}

function Shell() {
  const db = useDatabase();
  const location = useLocation();
  const queryClient = useQueryClient();
  const [opened, { toggle, close }] = useDisclosure();
  const previous = useRef(db.key);

  // Po zmianie bazy: zapamiętaj wybór i anuluj zapytania poprzedniej bazy.
  useEffect(() => {
    localStorage.setItem(LAST_DATABASE_KEY, db.key);
    if (previous.current !== db.key) void queryClient.cancelQueries({ queryKey: [previous.current] });
    previous.current = db.key;
  }, [db.key, queryClient]);

  useEffect(close, [location.pathname, close]);

  const section = location.pathname.split('/')[2];
  return (
    <AppShell header={{ height: 64 }} navbar={{ width: 240, breakpoint: 'sm', collapsed: { mobile: !opened } }} padding="md">
      <AppShell.Header>
        <Group h="100%" px="md" justify="space-between" wrap="nowrap">
          <Group gap="sm" wrap="nowrap">
            <Burger opened={opened} onClick={toggle} hiddenFrom="sm" size="sm" aria-label="Menu" />
            <IconBallFootball size={26} color="var(--mantine-color-blue-6)" />
            <Title order={4} visibleFrom="md">
              Rozgrywki piłkarskie
            </Title>
          </Group>
          <DatabaseSwitcher />
        </Group>
      </AppShell.Header>
      <AppShell.Navbar p="xs">
        <ScrollArea>
          <NavLink component={Link} to={`/${db.key}`} label="Start" leftSection={<IconHome size={18} />} active={!section} />
          {resourceOrder.map((key) => (
            <NavLink
              key={key}
              component={Link}
              to={`/${db.key}/${key}`}
              label={resources[key].title}
              leftSection={icons[key]}
              active={section === key}
            />
          ))}
        </ScrollArea>
        <Text size="xs" c="dimmed" mt="auto" p="xs">
          <IconUsers size={12} /> Konta i logowanie: poza zakresem tej wersji
        </Text>
      </AppShell.Navbar>
      <AppShell.Main>
        <DatabaseBanner />
        {/* Klucz bazy wymusza zamontowanie ekranów od nowa: formularze i szczegóły odświeżają się po zmianie bazy. */}
        <Fragment key={db.key}>
          <Outlet />
        </Fragment>
      </AppShell.Main>
    </AppShell>
  );
}

function DatabaseBanner() {
  const db = useDatabase();
  const status = useDatabaseStatus(db);
  if (db.mode === 'mock') {
    return (
      <Alert color="gray" mb="md" title={`${db.label}: dane testowe`}>
        Ta baza działa na danych przykładowych w przeglądarce, dopóki jej serwis nie udostępni kontraktu v1. Zmiany
        znikną po odświeżeniu strony.
      </Alert>
    );
  }
  if (status.state === 'offline' || status.state === 'mismatch') {
    return (
      <Alert color={status.state === 'offline' ? 'red' : 'orange'} mb="md" title={`${db.label}: baza ${status.state === 'offline' ? 'niedostępna' : 'niezgodna'}`}>
        {status.detail}
      </Alert>
    );
  }
  return null;
}
