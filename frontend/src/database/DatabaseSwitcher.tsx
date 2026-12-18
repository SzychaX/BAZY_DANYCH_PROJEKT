import { Badge, ColorSwatch, Group, SegmentedControl, Text, Tooltip, VisuallyHidden } from '@mantine/core';
import { useLocation, useNavigate } from 'react-router';
import { getConfig, type DatabaseConfig } from '../config/runtimeConfig';
import { getResource } from '../resources/definitions';
import { statusColor, statusLabel, useDatabaseStatus } from './status';
import { useDatabase } from './useDatabase';

export const LAST_DATABASE_KEY = 'football.database';

function StatusDot({ db }: { db: DatabaseConfig }) {
  const status = useDatabaseStatus(db);
  return (
    <Tooltip label={`${db.label}: ${statusLabel[status.state]}${status.detail ? ` – ${status.detail}` : ''}`}>
      <ColorSwatch color={`var(--mantine-color-${statusColor[status.state]}-6)`} size={10} withShadow={false}>
        <VisuallyHidden>{statusLabel[status.state]}</VisuallyHidden>
      </ColorSwatch>
    </Tooltip>
  );
}

/**
 * Przełącznik bazy. Zmiana bazy przenosi na listę tej samej sekcji bez identyfikatorów
 * (są lokalne dla bazy) i nie synchronizuje danych. Formularz z niezapisanymi zmianami
 * zapyta o potwierdzenie. Anulowanie zapytań poprzedniej bazy obsługuje DatabaseLayout.
 */
export function DatabaseSwitcher() {
  const current = useDatabase();
  const navigate = useNavigate();
  const location = useLocation();
  const { databases } = getConfig();

  const switchTo = (key: string) => {
    if (key === current.key) return;
    const section = location.pathname.split('/')[2];
    navigate(getResource(section) ? `/${key}/${section}` : `/${key}`);
  };

  return (
    <Group gap="xs" wrap="nowrap">
      <Text size="sm" c="dimmed" visibleFrom="sm" id="database-switcher-label">
        Baza:
      </Text>
      <SegmentedControl
        aria-labelledby="database-switcher-label"
        value={current.key}
        onChange={switchTo}
        data={databases.map((db) => ({
          value: db.key,
          label: (
            <Group gap={6} wrap="nowrap">
              <StatusDot db={db} />
              <span>{db.label}</span>
              {db.mode === 'mock' && (
                <Badge size="xs" variant="outline" color="gray">
                  mock
                </Badge>
              )}
            </Group>
          ),
        }))}
      />
    </Group>
  );
}
