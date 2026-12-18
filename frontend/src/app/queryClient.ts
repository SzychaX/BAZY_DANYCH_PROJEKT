import { QueryClient } from '@tanstack/react-query';
import { ApiError } from '../api/http';

export function createQueryClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: 10_000,
        // Ponawiamy tylko błędy sieci i niedostępność bazy, nigdy 4xx.
        retry: (count, error) => count < 1 && error instanceof ApiError && (error.isNetwork || error.status === 503),
      },
      mutations: { retry: false },
    },
  });
}
