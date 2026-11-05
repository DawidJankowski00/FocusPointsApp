import { browser } from 'wxt/browser';
import type { StoredState } from '@/lib/state/store';

const OFFLINE_AFTER_MS = 5 * 60 * 1000;
const MINUTE_MS = 60 * 1000;
const HOUR_MS = 60 * MINUTE_MS;
const MAX_MINUTES_ON_BADGE = 99;
const COLOR_NORMAL = '#6366f1';
const COLOR_DEBT = '#f43f5e';
const COLOR_OFFLINE = '#f59e0b';

/** Na ikonce mieszczą się około 4 znaki. Zaokrąglamy w górę, żeby „1m” nie znaczyło, że czas już minął. */
export function formatRemaining(remainingMs: number): string {
  if (remainingMs <= MINUTE_MS) {
    return '<1m';
  }

  const minutes = Math.ceil(remainingMs / MINUTE_MS);
  return minutes <= MAX_MINUTES_ON_BADGE ? `${minutes}m` : `${Math.ceil(remainingMs / HOUR_MS)}h`;
}

/** Czas do najbliższego wygaśnięcia: po nim coś znów się zablokuje. Null, gdy nic nie jest odblokowane. */
export function nearestUnlockRemainingMs(stored: StoredState, nowMs: number): number | null {
  const serverNowMs = nowMs + stored.clockOffsetMs;
  const remaining = stored.state.activeUnlocks
    .map((session) => Date.parse(session.expiresAtUtc) - serverNowMs)
    .filter((ms) => ms > 0);
  return remaining.length > 0 ? Math.min(...remaining) : null;
}

/** Za ile zmieni się tekst na ikonce. Ostatnią minutę kończy alarm wygaśnięcia. */
export function nextBadgeChangeMs(stored: StoredState | null, nowMs: number): number | null {
  const remainingMs = stored ? nearestUnlockRemainingMs(stored, nowMs) : null;
  if (remainingMs === null || remainingMs <= MINUTE_MS) {
    return null;
  }

  const minutes = Math.ceil(remainingMs / MINUTE_MS);
  if (minutes <= MAX_MINUTES_ON_BADGE) {
    return remainingMs - (minutes - 1) * MINUTE_MS;
  }

  const hours = Math.ceil(remainingMs / HOUR_MS);
  return Math.min(remainingMs - (hours - 1) * HOUR_MS, remainingMs - MAX_MINUTES_ON_BADGE * MINUTE_MS);
}

export function badgeFor(stored: StoredState | null, nowMs: number): { text: string; color: string } {
  if (!stored) {
    return { text: '', color: COLOR_NORMAL };
  }

  const remainingMs = nearestUnlockRemainingMs(stored, nowMs);
  if (remainingMs !== null) {
    return { text: formatRemaining(remainingMs), color: COLOR_NORMAL };
  }

  if (stored.lastSyncError && nowMs - stored.fetchedAtMs > OFFLINE_AFTER_MS) {
    return { text: '!', color: COLOR_OFFLINE };
  }

  // Dług zostaje na ikonce: to ostrzeżenie, a nie zwykłe saldo.
  const points = stored.state.profile.currentPoints;
  return points < 0 ? { text: String(points), color: COLOR_DEBT } : { text: '', color: COLOR_NORMAL };
}

export function badgeTitle(stored: StoredState | null, nowMs: number): string {
  if (!stored) {
    return 'FocusPoints';
  }

  const balance = `FocusPoints: ${stored.state.profile.currentPoints} pkt`;
  const remainingMs = nearestUnlockRemainingMs(stored, nowMs);
  return remainingMs === null ? balance : `${balance}, najbliższa blokada za ${formatRemaining(remainingMs)}`;
}

export async function updateBadge(stored: StoredState | null, nowMs = Date.now()): Promise<void> {
  const { text, color } = badgeFor(stored, nowMs);
  await browser.action.setBadgeText({ text });
  await browser.action.setBadgeBackgroundColor({ color });
  await browser.action.setTitle({ title: badgeTitle(stored, nowMs) });
}
