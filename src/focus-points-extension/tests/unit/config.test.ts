import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeBrowser } from 'wxt/testing';
import type { ActionResponse } from '@/lib/api/types';
import { apiBaseUrlOverride, getApiBaseUrl } from '@/lib/config';
import * as constants from '@/lib/constants';
import fixture from '../fixtures/action-response.json';

describe('business constants', () => {
  it('mirror FocusConstants', () => {
    expect(constants.POINTS_PER_MINUTE).toBe(2);
    expect(constants.WORK_TO_REWARD_RATIO).toBe(0.66);
    expect(constants.MIN_POINTS_BALANCE).toBe(-100);
    expect(constants.SUBTASK_MINUTES_MAX).toBe(182);
    expect(constants.MAX_ACTIVE_TASKS).toBe(60);
    expect(constants.SHOP_PACKAGES_MINUTES).toEqual([5, 15, 30]);
    expect(constants.GLOBAL_TARGET_ID).toBe('global');
  });
});

describe('contract fixture', () => {
  it('matches the TypeScript types', () => {
    const response = fixture as ActionResponse;
    expect(response.state.tasks[0]?.subtasks[0]?.pointsReward).toBe(10);
    expect(response.state.blockedTargets[0]?.domains).toContain('youtu.be');
    expect(response.state.profile.rolloverMode).toBe('DailyReset');
  });
});

describe('getApiBaseUrl', () => {
  beforeEach(() => {
    fakeBrowser.reset();
    vi.unstubAllEnvs();
  });

  it('prefers the override from settings and trims the slash', async () => {
    vi.stubEnv('WXT_API_BASE_URL', 'http://env/api');
    await apiBaseUrlOverride.setValue('http://localhost:9000/api/');
    expect(await getApiBaseUrl()).toBe('http://localhost:9000/api');
  });

  it('uses the environment value', async () => {
    vi.stubEnv('WXT_API_BASE_URL', 'http://env/api');
    expect(await getApiBaseUrl()).toBe('http://env/api');
  });

  it('fails clearly in production without configuration', async () => {
    vi.stubEnv('WXT_API_BASE_URL', '');
    vi.stubEnv('MODE', 'production');
    await expect(getApiBaseUrl()).rejects.toThrow('WXT_API_BASE_URL');
  });
});
