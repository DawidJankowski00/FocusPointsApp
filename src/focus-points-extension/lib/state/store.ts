import { storage } from 'wxt/storage';
import type { ActionResponse, UserStateResponse } from '@/lib/api/types';
import { computeClockOffsetMs } from './serverClock';

export interface StoredState {
  state: UserStateResponse;
  fetchedAtMs: number;
  clockOffsetMs: number;
  lastSyncError: string | null;
}

/**
 * Jeden kierunek przepływu: UI i background nie przekazują sobie stanu wiadomościami.
 * Każdy zapis wywołuje storage.onChanged, na który reagują background i otwarte strony.
 */
export const stateItem = storage.defineItem<StoredState | null>('local:fp:state', { fallback: null });

export async function saveState(state: UserStateResponse, localNowMs = Date.now()): Promise<StoredState> {
  const stored: StoredState = {
    state,
    fetchedAtMs: localNowMs,
    clockOffsetMs: computeClockOffsetMs(state.serverUtcNow, localNowMs),
    lastSyncError: null,
  };
  await stateItem.setValue(stored);
  return stored;
}

/** Każda mutacja zwraca pełny stan, więc nie potrzeba osobnego GET /state. */
export async function applyActionResponse(response: ActionResponse): Promise<StoredState> {
  return saveState(response.state);
}

export async function clearState(): Promise<void> {
  await stateItem.setValue(null);
}
