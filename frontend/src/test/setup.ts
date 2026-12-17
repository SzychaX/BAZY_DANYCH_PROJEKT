import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { setupServer } from 'msw/node';
import { afterAll, afterEach, beforeAll } from 'vitest';
import { setConfig } from '../config/runtimeConfig';
import { createHandlers, createStores } from '../mocks/handlers';

// Mantine korzysta z API przeglądarki, których jsdom nie implementuje.
Object.defineProperty(window, 'matchMedia', {
  writable: true,
  value: (query: string) => ({
    matches: false,
    media: query,
    onchange: null,
    addListener: () => {},
    removeListener: () => {},
    addEventListener: () => {},
    removeEventListener: () => {},
    dispatchEvent: () => false,
  }),
});
window.HTMLElement.prototype.scrollIntoView = () => {};
class ResizeObserverStub {
  observe() {}
  unobserve() {}
  disconnect() {}
}
window.ResizeObserver = ResizeObserverStub as unknown as typeof ResizeObserver;

export const testDatabases = ['relational', 'mongodb'];

export function testConfig() {
  setConfig({
    databases: [
      { key: 'relational', label: 'Relacyjna', mode: 'gateway' },
      { key: 'mongodb', label: 'MongoDB', mode: 'gateway' },
    ],
    defaultDatabase: 'relational',
  });
}

export const server = setupServer();

beforeAll(() => server.listen({ onUnhandledRequest: 'error' }));
afterEach(() => {
  cleanup();
  localStorage.clear();
  server.resetHandlers(...createHandlers(createStores(testDatabases)));
});
afterAll(() => server.close());

testConfig();
server.resetHandlers(...createHandlers(createStores(testDatabases)));
