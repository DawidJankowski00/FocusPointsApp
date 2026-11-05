import { devLogin, updateSettings } from '@/lib/api/endpoints';
import { applyActionResponse, clearState } from '@/lib/state/store';
import { syncState } from '@/lib/state/sync';
import { clearSession, sessionItem } from './session';

const DEFAULT_SERVER_TIME_ZONE = 'UTC';

export async function loginLocalDev(email: string): Promise<void> {
  const login = await devLogin(email.trim());
  await sessionItem.setValue({
    token: login.token,
    userId: login.userId,
    email: login.email,
    expiresAtUtc: login.expiresAtUtc,
    mode: 'LocalDev',
  });

  const synced = await syncState();

  // Nowy profil ma strefę UTC: pierwsze logowanie ustawia strefę przeglądarki.
  const browserTimeZone = Intl.DateTimeFormat().resolvedOptions().timeZone;
  if (synced?.state.profile.timeZoneId === DEFAULT_SERVER_TIME_ZONE && browserTimeZone !== DEFAULT_SERVER_TIME_ZONE) {
    await applyActionResponse(await updateSettings({ timeZoneId: browserTimeZone }));
  }
}

/** Czyści sesję i stan. Brak sesji oznacza brak blokowania: reguły i alarmy usuwa background. */
export async function logout(): Promise<void> {
  await clearSession();
  await clearState();
}
