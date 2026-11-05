import { browser } from 'wxt/browser';
import type { StoredState } from '@/lib/state/store';

const OFFLINE_AFTER_MS = 5 * 60 * 1000;
const COLOR_NORMAL = '#6366f1';
const COLOR_DEBT = '#f43f5e';
const COLOR_OFFLINE = '#f59e0b';

export function badgeFor(stored: StoredState | null, nowMs: number): { text: string; color: string } {
  if (!stored) {
    return { text: '', color: COLOR_NORMAL };
  }

  if (stored.lastSyncError && nowMs - stored.fetchedAtMs > OFFLINE_AFTER_MS) {
    return { text: '!', color: COLOR_OFFLINE };
  }

  const points = stored.state.profile.currentPoints;
  return { text: String(points), color: points < 0 ? COLOR_DEBT : COLOR_NORMAL };
}

export async function updateBadge(stored: StoredState | null, nowMs = Date.now()): Promise<void> {
  const { text, color } = badgeFor(stored, nowMs);
  await browser.action.setBadgeText({ text });
  await browser.action.setBadgeBackgroundColor({ color });
}
