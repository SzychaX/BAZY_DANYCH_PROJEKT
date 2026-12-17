import '@mantine/core/styles.css';
import '@mantine/dates/styles.css';
import '@mantine/notifications/styles.css';
import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { RouterProvider } from 'react-router';
import { Providers } from './app/Providers';
import { createQueryClient } from './app/queryClient';
import { createRouter } from './app/router';
import { loadConfig } from './config/runtimeConfig';

async function start() {
  const root = createRoot(document.getElementById('root')!);
  try {
    const config = await loadConfig();
    const mocked = config.databases.filter((db) => db.mode === 'mock').map((db) => db.key);
    if (mocked.length > 0) {
      // Dane testowe dla baz, których serwis nie udostępnia jeszcze kontraktu v1.
      const { startMockWorker } = await import('./mocks/browser');
      await startMockWorker(mocked);
    }
    root.render(
      <StrictMode>
        <Providers queryClient={createQueryClient()}>
          <RouterProvider router={createRouter()} />
        </Providers>
      </StrictMode>,
    );
  } catch (error) {
    root.render(
      <div role="alert" style={{ padding: 24, fontFamily: 'sans-serif' }}>
        <h1>Nie udało się uruchomić aplikacji</h1>
        <p>{error instanceof Error ? error.message : String(error)}</p>
      </div>,
    );
  }
}

void start();
