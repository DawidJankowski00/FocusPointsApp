import { getState } from '@/lib/api/endpoints';
import { ApiClientError } from '@/lib/api/errors';
import { getValidSession } from '@/lib/auth/session';
import { clearState, saveState, stateItem, type StoredState } from './store';

/** Pobiera stan z serwera. Błąd sieci zostawia poprzedni stan: blokowanie działa dalej na ostatnich danych. */
export async function syncState(): Promise<StoredState | null> {
  if (!(await getValidSession())) {
    return null;
  }

  try {
    return await saveState(await getState());
  } catch (error) {
    if (error instanceof ApiClientError && error.status === 401) {
      await clearState();
      return null;
    }

    const message = error instanceof Error ? error.message : 'Nie udało się pobrać stanu.';
    const previous = await stateItem.getValue();
    if (previous) {
      await stateItem.setValue({ ...previous, lastSyncError: message });
    }

    return previous;
  }
}
