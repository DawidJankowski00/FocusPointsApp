import { storage } from 'wxt/storage';

export interface Session {
  token: string;
  userId: string;
  email: string;
  expiresAtUtc: string;
  mode: 'LocalDev' | 'EntraId';
}

export const sessionItem = storage.defineItem<Session | null>('local:fp:session', {
  fallback: null,
});

export function isSessionValid(session: Session | null, nowMs = Date.now()): session is Session {
  return session !== null && Date.parse(session.expiresAtUtc) > nowMs;
}

/** Wygasły token traktujemy jak brak sesji. */
export async function getValidSession(): Promise<Session | null> {
  const session = await sessionItem.getValue();
  return isSessionValid(session) ? session : null;
}

export async function clearSession(): Promise<void> {
  await sessionItem.setValue(null);
}
