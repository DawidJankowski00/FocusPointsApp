import { useCallback, useState } from 'react';
import type { ActionResponse } from '@/lib/api/types';
import { applyActionResponse } from '@/lib/state/store';
import { useToast } from './Toast';

/** Mutacja API: stan ładowania, zapis pełnego stanu z odpowiedzi i komunikat sukcesu lub błędu. */
export function useAction() {
  const toast = useToast();
  const [busyKey, setBusyKey] = useState<string | null>(null);

  const run = useCallback(
    async (key: string, action: () => Promise<ActionResponse>): Promise<ActionResponse | null> => {
      setBusyKey(key);
      try {
        const response = await action();
        await applyActionResponse(response);
        toast.show('success', response.message);
        return response;
      } catch (error) {
        toast.show('error', error instanceof Error ? error.message : 'Operacja nie powiodła się.');
        return null;
      } finally {
        setBusyKey(null);
      }
    },
    [toast],
  );

  return { run, busyKey, isBusy: busyKey !== null };
}
