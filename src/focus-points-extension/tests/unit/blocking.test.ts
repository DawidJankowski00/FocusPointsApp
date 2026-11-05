import { beforeEach, describe, expect, it, vi } from 'vitest';
import { browser } from 'wxt/browser';
import { fakeBrowser } from 'wxt/testing';
import type { ActionResponse, BlockedTarget, UnlockSession, UserStateResponse } from '@/lib/api/types';
import { clearExpiryAlarms, ensureSyncAlarm, scheduleExpiryAlarms, SYNC_ALARM } from '@/lib/blocking/alarms';
import { applyBlockingFromStorage } from '@/lib/blocking/applyRules';
import { badgeFor, badgeTitle, formatRemaining, nextBadgeChangeMs } from '@/lib/blocking/badge';
import { enforceOpenTabs } from '@/lib/blocking/enforceTabs';
import {
  assignRuleIds,
  buildRules,
  computeBlockedTargets,
  diffRules,
  EMPTY_RULE_IDS,
  type DnrRule,
} from '@/lib/blocking/rules';
import { sessionItem } from '@/lib/auth/session';
import { saveState, stateItem, type StoredState } from '@/lib/state/store';
import fixture from '../fixtures/action-response.json';

const NOW = Date.parse('2026-11-04T18:00:00Z');
const base = (fixture as ActionResponse).state;

function target(id: string, overrides: Partial<BlockedTarget> = {}): BlockedTarget {
  return { ...base.blockedTargets[0]!, id, domains: [`${id}.com`], ...overrides };
}

function unlock(targetId: string, expiresAtUtc: string, id = `unlock_${targetId}`): UnlockSession {
  return { ...base.activeUnlocks[0]!, id, targetId, expiresAtUtc };
}

function state(blockedTargets: BlockedTarget[], activeUnlocks: UnlockSession[] = []): UserStateResponse {
  return { ...base, blockedTargets, activeUnlocks };
}

const LATER = '2026-11-04T18:05:00Z';
const EARLIER = '2026-11-04T17:55:00Z';

describe('computeBlockedTargets', () => {
  const ids = (s: UserStateResponse) => computeBlockedTargets(s, NOW).map((t) => t.id);

  it('blocks a target without a session', () => {
    expect(ids(state([target('a')]))).toEqual(['a']);
  });

  it('skips a target with an active session, but only that one', () => {
    expect(ids(state([target('a'), target('b')], [unlock('a', LATER)]))).toEqual(['b']);
  });

  it('global session unlocks everything', () => {
    expect(ids(state([target('a'), target('b')], [unlock('global', LATER)]))).toEqual([]);
  });

  it('expired session blocks again', () => {
    expect(ids(state([target('a')], [unlock('a', EARLIER)]))).toEqual(['a']);
  });

  it('skips disabled targets and android-only targets', () => {
    expect(ids(state([target('a', { isEnabled: false }), target('b', { domains: [] })]))).toEqual([]);
  });
});

describe('rule ids', () => {
  it('stay stable between calls and grow for new targets', () => {
    const first = assignRuleIds(['a', 'b'], EMPTY_RULE_IDS);
    expect(first.byTarget).toEqual({ a: 1, b: 2 });

    const second = assignRuleIds(['b', 'c'], first);
    expect(second.byTarget).toEqual({ b: 2, c: 3 });
    expect(second.next).toBe(4);
  });
});

describe('buildRules', () => {
  it('redirects main_frame requests to the blocked page', () => {
    const ids = assignRuleIds(['a b'], EMPTY_RULE_IDS);
    const [rule] = buildRules([target('a b', { domains: ['youtube.com', 'youtu.be'] })], ids);

    expect(rule).toEqual({
      id: 1,
      priority: 1,
      condition: { requestDomains: ['youtube.com', 'youtu.be'], resourceTypes: ['main_frame'] },
      action: { type: 'redirect', redirect: { extensionPath: '/blocked.html?target=a%20b' } },
    });
  });
});

describe('diffRules', () => {
  const rules = (...names: string[]) => {
    const ids = assignRuleIds(names, EMPTY_RULE_IDS);
    return buildRules(names.map((n) => target(n)), ids);
  };

  it('adds a missing rule', () => {
    const [a, b] = rules('a', 'b') as [DnrRule, DnrRule];
    expect(diffRules([a], [a, b])).toEqual({ removeRuleIds: [], addRules: [b] });
  });

  it('removes an obsolete rule', () => {
    const [a, b] = rules('a', 'b') as [DnrRule, DnrRule];
    expect(diffRules([a, b], [a])).toEqual({ removeRuleIds: [2], addRules: [] });
  });

  it('does nothing when nothing changed', () => {
    const all = rules('a', 'b');
    expect(diffRules(all, all)).toEqual({ removeRuleIds: [], addRules: [] });
  });

  it('replaces a changed rule', () => {
    const [a] = rules('a') as [DnrRule];
    const changed: DnrRule = { ...a, condition: { ...a.condition, requestDomains: ['inna.com'] } };
    expect(diffRules([a], [changed])).toEqual({ removeRuleIds: [1], addRules: [changed] });
  });
});

describe('alarms', () => {
  beforeEach(() => fakeBrowser.reset());

  it('schedules one alarm per active session, corrected by the clock offset', async () => {
    await scheduleExpiryAlarms([unlock('a', LATER), unlock('b', '2026-11-04T18:10:00Z')], 5000, NOW);

    const alarms = await browser.alarms.getAll();
    expect(alarms).toHaveLength(2);
    expect((await browser.alarms.get('fp:expire:unlock_a'))?.scheduledTime).toBe(Date.parse(LATER) - 5000);
  });

  it('skips expired sessions and replaces previous alarms', async () => {
    await scheduleExpiryAlarms([unlock('a', LATER)], 0, NOW);
    await scheduleExpiryAlarms([unlock('b', EARLIER)], 0, NOW);
    expect(await browser.alarms.getAll()).toEqual([]);
  });

  it('clearExpiryAlarms keeps the sync alarm', async () => {
    await ensureSyncAlarm();
    await scheduleExpiryAlarms([unlock('a', LATER)], 0, NOW);

    await clearExpiryAlarms();

    expect((await browser.alarms.getAll()).map((a) => a.name)).toEqual([SYNC_ALARM]);
  });
});

describe('enforceOpenTabs', () => {
  beforeEach(() => fakeBrowser.reset());

  it('redirects only matching http tabs', async () => {
    const blocked = await browser.tabs.create({ url: 'https://m.youtube.com/watch' });
    const other = await browser.tabs.create({ url: 'https://notyoutube.com/' });
    const internal = await browser.tabs.create({ url: 'chrome://extensions' });

    await enforceOpenTabs([target('t1', { domains: ['youtube.com'] })]);

    expect((await browser.tabs.get(blocked.id!)).url).toContain('/blocked.html?target=t1');
    expect((await browser.tabs.get(other.id!)).url).toBe('https://notyoutube.com/');
    expect((await browser.tabs.get(internal.id!)).url).toBe('chrome://extensions');
  });
});

describe('badgeFor', () => {
  const stored = (points: number, overrides: Partial<StoredState> = {}): StoredState => ({
    state: { ...base, activeUnlocks: [], profile: { ...base.profile, currentPoints: points } },
    fetchedAtMs: NOW,
    clockOffsetMs: 0,
    lastSyncError: null,
    ...overrides,
  });

  const withUnlocks = (...remainingMs: number[]): StoredState => {
    const value = stored(40);
    value.state = {
      ...value.state,
      activeUnlocks: remainingMs.map((ms, i) => ({
        ...base.activeUnlocks[0]!,
        id: `u${i}`,
        expiresAtUtc: new Date(NOW + ms).toISOString(),
      })),
    };
    return value;
  };

  it('does not show the balance', () => expect(badgeFor(stored(40), NOW).text).toBe(''));

  it('shows the time of the nearest unlock', () => {
    expect(badgeFor(withUnlocks(30 * 60_000, 5 * 60_000), NOW).text).toBe('5m');
  });

  it('ignores expired unlocks and uses the server clock', () => {
    expect(badgeFor(withUnlocks(-1000), NOW).text).toBe('');
    const shifted = { ...withUnlocks(5 * 60_000), clockOffsetMs: 2 * 60_000 };
    expect(badgeFor(shifted, NOW).text).toBe('3m');
  });

  it('formats time so that it fits on the icon', () => {
    expect(formatRemaining(30_000)).toBe('<1m');
    expect(formatRemaining(60_000)).toBe('<1m');
    expect(formatRemaining(60_001)).toBe('2m');
    expect(formatRemaining(99 * 60_000)).toBe('99m');
    expect(formatRemaining(99 * 60_000 + 1)).toBe('2h');
  });

  it('schedules the next change of the text', () => {
    expect(nextBadgeChangeMs(withUnlocks(4.5 * 60_000), NOW)).toBe(30_000);
    expect(nextBadgeChangeMs(withUnlocks(45_000), NOW)).toBeNull();
    expect(nextBadgeChangeMs(withUnlocks(120 * 60_000), NOW)).toBe(21 * 60_000);
    expect(nextBadgeChangeMs(null, NOW)).toBeNull();
  });

  it('keeps the balance in the tooltip', () => {
    expect(badgeTitle(withUnlocks(5 * 60_000), NOW)).toBe('FocusPoints: 40 pkt, najbliższa blokada za 5m');
  });

  it('is red for debt', () => expect(badgeFor(stored(-5), NOW)).toEqual({ text: '-5', color: '#f43f5e' }));
  it('is empty when logged out', () => expect(badgeFor(null, NOW).text).toBe(''));

  it('shows ! only after 5 minutes without a connection', () => {
    const offline = stored(40, { lastSyncError: 'x' });
    expect(badgeFor(offline, NOW + 60_000).text).toBe('');
    expect(badgeFor(offline, NOW + 6 * 60_000).text).toBe('!');
  });
});

describe('applyBlockingFromStorage', () => {
  let rules: DnrRule[];

  beforeEach(async () => {
    fakeBrowser.reset();
    rules = [];
    Object.assign(browser, {
      declarativeNetRequest: {
        getDynamicRules: vi.fn(async () => rules),
        updateDynamicRules: vi.fn(async ({ removeRuleIds, addRules }: { removeRuleIds: number[]; addRules: DnrRule[] }) => {
          rules = rules.filter((rule) => !removeRuleIds.includes(rule.id)).concat(addRules);
        }),
      },
    });
    Object.assign(browser.action, { setBadgeText: vi.fn(async () => {}), setBadgeBackgroundColor: vi.fn(async () => {}), setTitle: vi.fn(async () => {}) });
    await sessionItem.setValue({ token: 't', userId: 'u', email: 'a@b.c', expiresAtUtc: '2999-01-01T00:00:00Z', mode: 'LocalDev' });
  });

  const nowIso = () => new Date().toISOString();

  it('creates rules from the stored state', async () => {
    await saveState({ ...state([target('a')]), serverUtcNow: nowIso() });
    await applyBlockingFromStorage();
    expect(rules.map((r) => r.condition.requestDomains)).toEqual([['a.com']]);
  });

  it('removes everything without a session', async () => {
    await saveState({ ...state([target('a')]), serverUtcNow: nowIso() });
    await applyBlockingFromStorage();

    await sessionItem.setValue(null);
    await applyBlockingFromStorage();

    expect(rules).toEqual([]);
  });

  it('drops the rule once the target is unlocked and sets an alarm', async () => {
    const expires = new Date(Date.now() + 60_000).toISOString();
    await saveState({ ...state([target('a')]), serverUtcNow: nowIso() });
    await applyBlockingFromStorage();
    expect(rules).toHaveLength(1);

    await saveState({ ...state([target('a')], [unlock('a', expires)]), serverUtcNow: nowIso() });
    await applyBlockingFromStorage();

    expect(rules).toEqual([]);
    expect(await browser.alarms.getAll()).toHaveLength(1);
  });

  it('keeps blocking on the last known state while offline', async () => {
    await saveState({ ...state([target('a')]), serverUtcNow: nowIso() });
    const stored = await stateItem.getValue();
    await stateItem.setValue({ ...stored!, lastSyncError: 'offline' });

    await applyBlockingFromStorage();

    expect(rules).toHaveLength(1);
  });

  it('runs overlapping calls one after another', async () => {
    await saveState({ ...state([target('a')]), serverUtcNow: nowIso() });

    await Promise.all([applyBlockingFromStorage(), applyBlockingFromStorage(), applyBlockingFromStorage()]);

    expect(rules).toHaveLength(1);
  });
});
