import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeBrowser } from 'wxt/testing';
import type { ActionResponse, UserStateResponse } from '@/lib/api/types';
import { loginLocalDev, logout } from '@/lib/auth/localDevLogin';
import { getValidSession, isSessionValid, sessionItem, type Session } from '@/lib/auth/session';
import { apiBaseUrlOverride } from '@/lib/config';
import { computeClockOffsetMs, serverNow } from '@/lib/state/serverClock';
import { applyActionResponse, saveState, stateItem } from '@/lib/state/store';
import { syncState } from '@/lib/state/sync';
import fixture from '../fixtures/action-response.json';

const response = fixture as ActionResponse;
const state: UserStateResponse = response.state;

const session: Session = {
  token: 't',
  userId: 'u',
  email: 'a@b.c',
  expiresAtUtc: '2999-01-01T00:00:00Z',
  mode: 'LocalDev',
};

beforeEach(async () => {
  fakeBrowser.reset();
  await apiBaseUrlOverride.setValue('http://api.test/api');
});

describe('session', () => {
  it('reads back what was saved', async () => {
    await sessionItem.setValue(session);
    await expect(getValidSession()).resolves.toEqual(session);
  });

  it('treats an expired token as no session', async () => {
    await sessionItem.setValue({ ...session, expiresAtUtc: '2020-01-01T00:00:00Z' });
    await expect(getValidSession()).resolves.toBeNull();
    expect(isSessionValid(null)).toBe(false);
  });

  it('logout clears session and state keys', async () => {
    await sessionItem.setValue(session);
    await saveState(state);

    await logout();

    expect(await sessionItem.getValue()).toBeNull();
    expect(await stateItem.getValue()).toBeNull();
  });
});

describe('loginLocalDev', () => {
  function stubApi(profileTimeZone: string) {
    const calls: string[] = [];
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string, init: RequestInit) => {
        calls.push(`${init.method} ${url.replace('http://api.test/api', '')}`);
        if (url.endsWith('/dev/login')) {
          return Response.json({ token: 'tok', userId: 'dev_1', email: 'a@b.c', expiresAtUtc: '2999-01-01T00:00:00Z' });
        }

        const withZone = { ...state, profile: { ...state.profile, timeZoneId: profileTimeZone } };
        return url.endsWith('/settings')
          ? Response.json({ state: { ...withZone, profile: { ...withZone.profile, timeZoneId: 'Europe/Warsaw' } }, pointsDelta: 0, message: '' })
          : Response.json(withZone);
      }),
    );
    return calls;
  }

  it('saves the session and syncs the state', async () => {
    const calls = stubApi('Europe/Warsaw');

    await loginLocalDev(' a@b.c ');

    expect((await sessionItem.getValue())?.token).toBe('tok');
    expect((await stateItem.getValue())?.state.profile.currentPoints).toBe(40);
    expect(calls).toEqual(['POST /dev/login', 'GET /state']);
  });

  it('sends the browser time zone for a new UTC profile', async () => {
    vi.spyOn(Intl, 'DateTimeFormat').mockReturnValue({
      resolvedOptions: () => ({ timeZone: 'Europe/Warsaw' }),
    } as Intl.DateTimeFormat);
    const calls = stubApi('UTC');

    await loginLocalDev('a@b.c');

    expect(calls).toContain('PUT /settings');
    expect((await stateItem.getValue())?.state.profile.timeZoneId).toBe('Europe/Warsaw');
  });
});

describe('server clock', () => {
  it('computes the offset between server and local time', () => {
    const local = Date.parse('2026-11-04T18:00:00Z');
    expect(computeClockOffsetMs('2026-11-04T18:00:05Z', local)).toBe(5000);
    expect(computeClockOffsetMs('2026-11-04T17:59:55Z', local)).toBe(-5000);
  });

  it('applies the offset to the local clock', () => {
    expect(serverNow(5000, 1000)).toBe(6000);
  });
});

describe('state store', () => {
  it('stores the state with its clock offset', async () => {
    const stored = await saveState(state, Date.parse('2026-11-04T17:59:50Z'));
    expect(stored.clockOffsetMs).toBe(10_000);
    expect(stored.lastSyncError).toBeNull();
    expect(await stateItem.getValue()).toEqual(stored);
  });

  it('applyActionResponse overwrites the state', async () => {
    await saveState({ ...state, localDate: 'stara' });
    await applyActionResponse(response);
    expect((await stateItem.getValue())?.state.localDate).toBe('2026-11-04');
  });
});

describe('syncState', () => {
  beforeEach(() => sessionItem.setValue(session));

  it('saves a fresh state', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => Response.json(state)));
    await syncState();
    expect((await stateItem.getValue())?.state.profile.currentPoints).toBe(40);
  });

  it('keeps the previous state on a network error and records it', async () => {
    await saveState(state);
    vi.stubGlobal('fetch', vi.fn(async () => Promise.reject(new TypeError('offline'))));

    await syncState();

    const stored = await stateItem.getValue();
    expect(stored?.state.profile.currentPoints).toBe(40);
    expect(stored?.lastSyncError).toBe('Brak połączenia z serwerem FocusPoints');
  });

  it('does nothing without a session', async () => {
    await sessionItem.setValue(null);
    const fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);

    await expect(syncState()).resolves.toBeNull();
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it('clears the state after 401', async () => {
    await saveState(state);
    vi.stubGlobal('fetch', vi.fn(async () => Response.json({ errorCode: 'UNAUTHENTICATED', message: 'x' }, { status: 401 })));

    await syncState();

    expect(await stateItem.getValue()).toBeNull();
    expect(await sessionItem.getValue()).toBeNull();
  });
});
