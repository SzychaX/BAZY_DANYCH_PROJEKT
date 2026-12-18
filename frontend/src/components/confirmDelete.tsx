import { Text } from '@mantine/core';
import { modals } from '@mantine/modals';
import { notifications } from '@mantine/notifications';
import { ApiError, errorMessage } from '../api/http';

/** Potwierdzenie usunięcia. 409 (rekord w użyciu) pokazuje komunikat serwera zamiast ogólnego błędu. */
export function confirmDelete(options: { what: string; onConfirm: () => Promise<unknown>; onDeleted?: () => void }) {
  modals.openConfirmModal({
    title: 'Usunąć rekord?',
    children: (
      <Text size="sm">
        Usuwasz: <strong>{options.what}</strong>. Tej operacji nie można cofnąć.
      </Text>
    ),
    labels: { confirm: 'Usuń', cancel: 'Anuluj' },
    confirmProps: { color: 'red' },
    onConfirm: async () => {
      try {
        await options.onConfirm();
        notifications.show({ color: 'green', message: 'Rekord został usunięty.' });
        options.onDeleted?.();
      } catch (error) {
        notifications.show({
          color: 'red',
          title: error instanceof ApiError && error.status === 409 ? 'Rekord jest w użyciu' : 'Nie usunięto rekordu',
          message: errorMessage(error),
        });
      }
    },
  });
}
