import { useCallback, useEffect, useState } from 'react';
import type { WxtStorageItem } from 'wxt/storage';
import { sessionItem, type Session } from '@/lib/auth/session';
import { stateItem, type StoredState } from './store';
import { syncState } from './sync';

const STALE_AFTER_MS = 2 * 60 * 1000;

/** Bieżąca wartość z chrome.storage; undefined do czasu pierwszego odczytu. */
export function useStoredValue<T>(item: WxtStorageItem<T, Record<string, unknown>>): T | undefined {
  const [value, setValue] = useState<T>();

  useEffect(() => {
    let active = true;
    void item.getValue().then((current) => {
      if (active) {
        setValue(current);
      }
    });
    const unwatch = item.watch((next) => setValue(next));
    return () => {
      active = false;
      unwatch();
    };
  }, [item]);

  return value;
}

export function useSession(): Session | null | undefined {
  return useStoredValue<Session | null>(sessionItem);
}

export function useFocusState() {
  const stored = useStoredValue<StoredState | null>(stateItem);
  const refresh = useCallback(() => syncState(), []);

  return {
    isLoading: stored === undefined,
    state: stored?.state ?? null,
    clockOffsetMs: stored?.clockOffsetMs ?? 0,
    isStale: stored ? Date.now() - stored.fetchedAtMs > STALE_AFTER_MS : false,
    lastSyncError: stored?.lastSyncError ?? null,
    refresh,
  };
}
