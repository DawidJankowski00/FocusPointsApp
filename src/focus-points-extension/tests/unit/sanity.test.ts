import { beforeEach, describe, expect, it } from 'vitest';
import { fakeBrowser } from 'wxt/testing';

describe('fakeBrowser', () => {
  beforeEach(() => fakeBrowser.reset());

  it('stores values in memory', async () => {
    await fakeBrowser.storage.local.set({ key: 'value' });
    expect(await fakeBrowser.storage.local.get('key')).toEqual({ key: 'value' });
  });
});
