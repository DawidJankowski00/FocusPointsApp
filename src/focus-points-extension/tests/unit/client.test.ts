import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeBrowser } from 'wxt/testing';
import { request } from '@/lib/api/client';
import { getState, purchaseUnlock } from '@/lib/api/endpoints';
import { ApiClientError } from '@/lib/api/errors';
import { sessionItem, type Session } from '@/lib/auth/session';
import { apiBaseUrlOverride } from '@/lib/config';

const session: Session = {
  token: 'token-1',
  userId: 'dev_1',
  email: 'a@b.c',
  expiresAtUtc: '2999-01-01T00:00:00Z',
  mode: 'LocalDev',
};

function respond(status: number, body: unknown) {
  return vi.fn(async () => new Response(JSON.stringify(body), { status }));
}

beforeEach(async () => {
  fakeBrowser.reset();
  await apiBaseUrlOverride.setValue('http://api.test/api');
  await sessionItem.setValue(session);
});

describe('request', () => {
  it('sends the bearer token and json body', async () => {
    const fetchMock = respond(200, { state: {} });
    vi.stubGlobal('fetch', fetchMock);

    await purchaseUnlock({ targetId: 'global', minutes: 5 });

    const [url, init] = fetchMock.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe('http://api.test/api/unlocks/purchase');
    expect(init.method).toBe('POST');
    expect(init.body).toBe('{"targetId":"global","minutes":5}');
    expect(init.headers).toMatchObject({ Authorization: 'Bearer token-1', 'Content-Type': 'application/json' });
  });

  it('returns the parsed response', async () => {
    vi.stubGlobal('fetch', respond(200, { localDate: '2026-11-04' }));
    await expect(getState()).resolves.toEqual({ localDate: '2026-11-04' });
  });

  it('maps ApiError with a polish message', async () => {
    vi.stubGlobal('fetch', respond(409, { errorCode: 'INSUFFICIENT_POINTS', message: 'x', correlationId: 'c' }));

    const error = await getState().catch((e: unknown) => e);

    expect(error).toBeInstanceOf(ApiClientError);
    expect(error).toMatchObject({
      kind: 'http',
      status: 409,
      errorCode: 'INSUFFICIENT_POINTS',
      message: 'Za mało punktów. Wykonaj zadanie, aby zdobyć więcej.',
    });
  });

  it('keeps the server message for validation errors', async () => {
    vi.stubGlobal('fetch', respond(400, { errorCode: 'VALIDATION_FAILED', message: 'Tytuł jest wymagany.' }));
    await expect(getState()).rejects.toThrow('Tytuł jest wymagany.');
  });

  it('survives an error response without json', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response('Bad gateway', { status: 502 })));
    await expect(getState()).rejects.toMatchObject({ kind: 'http', status: 502, errorCode: 'INTERNAL_ERROR' });
  });

  it('clears the session on 401', async () => {
    vi.stubGlobal('fetch', respond(401, { errorCode: 'UNAUTHENTICATED', message: 'x' }));

    await expect(getState()).rejects.toMatchObject({ status: 401 });

    expect(await sessionItem.getValue()).toBeNull();
  });

  it('reports a network failure', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => Promise.reject(new TypeError('Failed to fetch'))));

    await expect(getState()).rejects.toMatchObject({
      kind: 'network',
      message: 'Brak połączenia z serwerem FocusPoints',
    });
    expect(await sessionItem.getValue()).toEqual(session);
  });

  it('reports a timeout after 10 seconds', async () => {
    vi.useFakeTimers();
    try {
      vi.stubGlobal(
        'fetch',
        vi.fn(
          (_url: string, init: RequestInit) =>
            new Promise((_, reject) => {
              init.signal?.addEventListener('abort', () => reject(new DOMException('Aborted', 'AbortError')));
            }),
        ),
      );

      const pending = request('GET', '/state').catch((e: unknown) => e);
      await vi.advanceTimersByTimeAsync(10_000);

      expect(await pending).toMatchObject({ kind: 'timeout' });
    } finally {
      vi.useRealTimers();
    }
  });

  it('skips the token for anonymous calls', async () => {
    const fetchMock = respond(200, {});
    vi.stubGlobal('fetch', fetchMock);

    await request('GET', '/health', undefined, { authenticated: false });

    const [, init] = fetchMock.mock.calls[0] as unknown as [string, RequestInit];
    expect(init.headers).not.toHaveProperty('Authorization');
  });
});
