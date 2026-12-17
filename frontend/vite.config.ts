/// <reference types="vitest/config" />
import { defineConfig, loadEnv, type ProxyOptions } from 'vite';
import react from '@vitejs/plugin-react';

/**
 * Serwer deweloperski udaje bramkę z kontraktu: /db/{baza}/api/v1/... trafia do /api/v1/... wybranego backendu.
 * Adresy backendów można nadpisać zmiennymi środowiskowymi (np. w .env.local).
 */
function gatewayProxy(env: Record<string, string>): Record<string, ProxyOptions> {
  const targets = {
    'object-relational': env.BACKEND_OBJECT_RELATIONAL_URL ?? 'http://localhost:8000',
    relational: env.BACKEND_RELATIONAL_URL ?? 'http://localhost:8001',
    mongodb: env.BACKEND_MONGODB_URL ?? 'http://localhost:8002',
  };
  return Object.fromEntries(
    Object.entries(targets).map(([key, target]) => [
      `/db/${key}/`,
      {
        target,
        changeOrigin: true,
        rewrite: (path: string) => path.replace(`/db/${key}`, ''),
        headers: { 'X-Forwarded-Prefix': `/db/${key}` },
      },
    ]),
  );
}

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), 'BACKEND_');
  const proxy = gatewayProxy(env);
  return {
    plugins: [react()],
    server: { port: 5173, strictPort: true, proxy },
    preview: { port: 4173, proxy },
    build: {
      rollupOptions: {
        output: {
          // Duże biblioteki zmieniają się rzadziej niż kod aplikacji, więc trzymamy je w osobnych plikach (lepszy cache).
          manualChunks(id: string) {
            if (!id.includes('node_modules')) return undefined;
            if (id.includes('@mantine') || id.includes('@tabler')) return 'ui';
            if (/node_modules[\\/](react|react-dom|react-router|scheduler)[\\/]/.test(id)) return 'react';
            // Reszta (m.in. MSW, ładowany leniwie tylko dla baz w trybie mock) zostaje przy domyślnym podziale.
            return undefined;
          },
        },
      },
    },
    test: {
      globals: true,
      environment: 'jsdom',
      setupFiles: ['./src/test/setup.ts'],
      css: false,
      include: ['src/**/*.test.{ts,tsx}'],
    },
  };
});
