import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { MutationCache, QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { RouterProvider } from '@tanstack/react-router';
import { successMessages, type SuccessKey } from '@griffy/contracts';
import { toast, Toaster } from '@griffy/ui';
import { ApiError, detectDataUrl } from './api';
import { router } from './router';
import './styles.css';

declare module '@tanstack/react-query' {
  interface Register {
    /** Mutations declare their success message once; feedback is handled globally (no duplicated toasts). */
    mutationMeta: { success?: SuccessKey };
  }
}

const queryClient = new QueryClient({
  defaultOptions: { queries: { refetchOnWindowFocus: false } },
  mutationCache: new MutationCache({
    onSuccess: (_data, _variables, _context, mutation) => {
      const key = mutation.meta?.success;
      if (key) toast.success(successMessages[key]);
      // Any change refreshes every screen (names, clubs, arts, rivalries...): nothing shows stale data.
      void queryClient.invalidateQueries();
    },
    onError: (error) => {
      // Validation errors are shown next to the fields; every other error also gets a toast with guidance.
      if (error instanceof ApiError && error.code === 'validation_failed') return;
      toast.error(error.message, error instanceof ApiError ? error.guidance : undefined);
    },
  }),
});

const root = document.getElementById('root');
if (!root) throw new Error('Root element not found.');

await detectDataUrl();

createRoot(root).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
      <Toaster />
    </QueryClientProvider>
  </StrictMode>,
);
