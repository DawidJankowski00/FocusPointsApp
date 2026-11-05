import type { Worker } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import type { ActionResponse, DevLoginResponse, UserStateResponse } from '../../lib/api/types';

export const API_URL = 'http://localhost:7071/api';

export class ApiUser {
  private constructor(readonly login: DevLoginResponse) {}

  static async create(): Promise<ApiUser> {
    const response = await fetch(`${API_URL}/dev/login`, {
      method: 'POST',
      body: JSON.stringify({ email: `e2e-${randomUUID()}@focuspoints.local` }),
    });
    return new ApiUser((await response.json()) as DevLoginResponse);
  }

  static fromToken(token: string): ApiUser {
    return new ApiUser({ token, userId: '', email: '', expiresAtUtc: '' });
  }

  async call<T>(method: string, path: string, body?: unknown): Promise<T> {
    const response = await fetch(`${API_URL}${path}`, {
      method,
      headers: { Authorization: `Bearer ${this.login.token}` },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    if (!response.ok) {
      throw new Error(`${method} ${path}: ${response.status} ${await response.text()}`);
    }

    return (await response.json()) as T;
  }

  state = () => this.call<UserStateResponse>('GET', '/state');

  async givePoints(points: number): Promise<void> {
    const created = await this.call<ActionResponse>('POST', '/tasks', {
      title: `Punkty ${points}`,
      allocationMode: 'Manual',
      pointsReward: points,
    });
    const task = created.state.tasks.find((t) => t.title === `Punkty ${points}` && !t.isCompleted)!;
    await this.call('POST', `/tasks/${task.id}/complete`);
  }

  async addTarget(name: string, domains: string[]): Promise<string> {
    const created = await this.call<ActionResponse>('POST', '/targets', { name, domains });
    return created.state.blockedTargets.find((t) => t.name === name)!.id;
  }
}

/** Zapis jak po zalogowaniu: background reaguje na zmianę w chrome.storage. */
export async function signIn(worker: Worker, user: ApiUser, state?: UserStateResponse): Promise<void> {
  await putInStorage(worker, {
    'fp:session': {
      token: user.login.token,
      userId: user.login.userId,
      email: user.login.email,
      expiresAtUtc: user.login.expiresAtUtc,
      mode: 'LocalDev',
    },
  });
  await putState(worker, state ?? (await user.state()));
}

export async function putState(worker: Worker, state: UserStateResponse): Promise<void> {
  await putInStorage(worker, {
    'fp:state': { state, fetchedAtMs: Date.now(), clockOffsetMs: 0, lastSyncError: null },
  });
}

export async function putInStorage(worker: Worker, values: Record<string, unknown>): Promise<void> {
  await worker.evaluate((items) => chrome.storage.local.set(items), values);
}

export const dynamicRuleCount = (worker: Worker) =>
  worker.evaluate(async () => (await chrome.declarativeNetRequest.getDynamicRules()).length);

export const badgeText = (worker: Worker) => worker.evaluate(() => chrome.action.getBadgeText({}));
