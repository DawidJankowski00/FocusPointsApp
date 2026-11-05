import { browser } from 'wxt/browser';
import type { UnlockSession } from '@/lib/api/types';

export const SYNC_ALARM = 'fp:sync';
export const EXPIRE_ALARM_PREFIX = 'fp:expire:';
export const BADGE_ALARM = 'fp:badge';

/** Zastępuje setTimeout, który w usypianym Service Workerze nie zadziała. */
export async function scheduleExpiryAlarms(sessions: UnlockSession[], clockOffsetMs: number, serverNowMs: number) {
  await clearExpiryAlarms();
  for (const session of sessions) {
    const expiresAtMs = Date.parse(session.expiresAtUtc);
    if (expiresAtMs > serverNowMs) {
      // Alarm działa na zegarze lokalnym, a sesja wygasa na zegarze serwera.
      await browser.alarms.create(`${EXPIRE_ALARM_PREFIX}${session.id}`, { when: expiresAtMs - clockOffsetMs });
    }
  }
}

export async function clearExpiryAlarms() {
  const alarms = await browser.alarms.getAll();
  await Promise.all(
    alarms.filter((alarm) => alarm.name.startsWith(EXPIRE_ALARM_PREFIX)).map((alarm) => browser.alarms.clear(alarm.name)),
  );
}

/** Budzi Service Worker, gdy zmienia się tekst na ikonce. */
export async function scheduleBadgeAlarm(delayMs: number | null, nowMs = Date.now()) {
  await browser.alarms.clear(BADGE_ALARM);
  if (delayMs !== null) {
    await browser.alarms.create(BADGE_ALARM, { when: nowMs + delayMs });
  }
}

/** Co minutę: lokalnie zastępuje realtime, łapie zakupy z telefonu i rozliczenie o północy. */
export async function ensureSyncAlarm() {
  if (!(await browser.alarms.get(SYNC_ALARM))) {
    await browser.alarms.create(SYNC_ALARM, { periodInMinutes: 1 });
  }
}
