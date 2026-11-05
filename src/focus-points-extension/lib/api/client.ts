import { clearSession, getValidSession } from '@/lib/auth/session';
import { getApiBaseUrl } from '@/lib/config';
import { ApiClientError, messageForError } from './errors';
import type { ApiError } from './types';

const REQUEST_TIMEOUT_MS = 10_000;

export interface RequestOptions {
  /** Czy dołączyć token sesji; wyłączone dla /health i /dev/login. */
  authenticated?: boolean;
}

export async function request<T>(
  method: string,
  path: string,
  body?: unknown,
  { authenticated = true }: RequestOptions = {},
): Promise<T> {
  const headers: Record<string, string> = {};
  if (body !== undefined) {
    headers['Content-Type'] = 'application/json';
  }

  if (authenticated) {
    const session = await getValidSession();
    if (session) {
      headers.Authorization = `Bearer ${session.token}`;
    }
  }

  const baseUrl = await getApiBaseUrl();
  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), REQUEST_TIMEOUT_MS);

  let response: Response;
  try {
    response = await fetch(`${baseUrl}${path}`, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
      signal: controller.signal,
    });
  } catch {
    throw controller.signal.aborted
      ? new ApiClientError('timeout', 'Serwer FocusPoints nie odpowiada.')
      : new ApiClientError('network', 'Brak połączenia z serwerem FocusPoints');
  } finally {
    clearTimeout(timeout);
  }

  if (response.ok) {
    return (await response.json()) as T;
  }

  if (response.status === 401 && authenticated) {
    await clearSession();
  }

  throw await toApiError(response);
}

async function toApiError(response: Response): Promise<ApiClientError> {
  const error = (await response.json().catch(() => null)) as ApiError | null;
  const code = error?.errorCode ?? 'INTERNAL_ERROR';
  return new ApiClientError('http', messageForError(code, error?.message), response.status, code);
}
