import { setupWorker } from 'msw/browser';
import { createHandlers, createStores } from './handlers';

/** Uruchamia mock tylko dla baz oznaczonych w config.json jako "mock". Pozostałe żądania przechodzą dalej. */
export async function startMockWorker(databaseKeys: string[]): Promise<void> {
  const worker = setupWorker(...createHandlers(createStores(databaseKeys)));
  await worker.start({ onUnhandledRequest: 'bypass', quiet: true });
}
