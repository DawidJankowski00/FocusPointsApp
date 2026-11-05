import http from 'node:http';
import { expect, SITE_HOST, SITE_PORT, SITE_TITLE, test } from './fixtures';
import { ApiUser, badgeText, dynamicRuleCount, putInStorage, putState, signIn } from './helpers';

test('a blocked domain and its subdomain redirect to the blocked page', async ({ context, serviceWorker, extensionId, site }) => {
  const user = await ApiUser.create();
  const targetId = await user.addTarget('Testowa', [SITE_HOST]);
  await signIn(serviceWorker, user);
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(1);

  const page = await context.newPage();
  await page.goto(site);
  await expect(page).toHaveURL(`chrome-extension://${extensionId}/blocked.html?target=${targetId}`);

  await page.goto(`http://m.${SITE_HOST}:${SITE_PORT}/`);
  await expect(page).toHaveURL(/blocked\.html/);
});

test('other domains are not blocked', async ({ context, serviceWorker, site }) => {
  const user = await ApiUser.create();
  await user.addTarget('Inna', ['example.com']);
  await signIn(serviceWorker, user);
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(1);

  const page = await context.newPage();
  await page.goto(site);
  await expect(page).toHaveTitle(SITE_TITLE);
});

test('purchased unlock removes the block; the open tab is blocked again on expiry', async ({ context, serviceWorker, site }) => {
  const user = await ApiUser.create();
  await user.givePoints(20);
  const targetId = await user.addTarget('Testowa', [SITE_HOST]);
  await signIn(serviceWorker, user);
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(1);
  await expect.poll(() => badgeText(serviceWorker)).toBe('');

  await user.call('POST', '/unlocks/purchase', { targetId, minutes: 5 });
  const unlocked = await user.state();
  await putState(serviceWorker, unlocked);
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(0);
  await expect.poll(() => badgeText(serviceWorker)).toBe('5m');

  const page = await context.newPage();
  await page.goto(site);
  await expect(page).toHaveTitle(SITE_TITLE);

  // Przyspieszenie: ta sama sesja wygasa za 3 s.
  const soon = new Date(Date.now() + 3000).toISOString();
  const session = { ...unlocked.activeUnlocks[0]!, expiresAtUtc: soon };
  await putState(serviceWorker, { ...unlocked, activeUnlocks: [session], serverUtcNow: new Date().toISOString() });

  await expect(page).toHaveURL(/blocked\.html/, { timeout: 15_000 });
});

test('global unlock opens every target', async ({ context, serviceWorker, site }) => {
  const user = await ApiUser.create();
  await user.givePoints(20);
  await user.addTarget('Testowa', [SITE_HOST]);
  await user.call('POST', '/unlocks/purchase', { targetId: 'global', minutes: 5 });
  await signIn(serviceWorker, user);
  await expect.poll(() => badgeText(serviceWorker)).toBe('5m');

  const page = await context.newPage();
  await page.goto(site);
  await expect(page).toHaveTitle(SITE_TITLE);
});

test('a navigation answered by the site service worker is blocked too', async ({ context, serviceWorker }) => {
  // *.localhost to bezpieczny kontekst, więc strona może mieć service workera bez HTTPS.
  const host = 'sw.localhost';
  const url = `http://${host}:4322/`;
  const server = http.createServer((request, response) => {
    if (request.url === '/sw.js') {
      response.setHeader('content-type', 'text/javascript');
      response.end(`
        self.addEventListener('install', () => self.skipWaiting());
        self.addEventListener('activate', (e) => e.waitUntil(self.clients.claim()));
        self.addEventListener('fetch', (e) => {
          if (e.request.mode === 'navigate') {
            e.respondWith(new Response('<title>Z workera</title>', { headers: { 'content-type': 'text/html' } }));
          }
        });`);
      return;
    }

    response.setHeader('content-type', 'text/html');
    response.end(`<title>Z sieci</title><script>navigator.serviceWorker.register('/sw.js')</script>`);
  });
  await new Promise<void>((resolve) => server.listen(4322, '127.0.0.1', resolve));

  try {
    const user = await ApiUser.create();
    await signIn(serviceWorker, user);
    const first = await context.newPage();
    await first.goto(url);
    await first.waitForFunction(() => navigator.serviceWorker.controller !== null);
    const other = await context.newPage();
    await other.goto('about:blank');

    await user.addTarget('Worker', [host]);
    await putState(serviceWorker, await user.state());
    await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(1);

    await other.goto(url).catch(() => {});
    await expect(other).toHaveURL(/blocked\.html/);
  } finally {
    server.closeAllConnections();
    await new Promise((resolve) => server.close(resolve));
  }
});

test('blocking survives a stopped service worker', async ({ context, serviceWorker, site }) => {
  const user = await ApiUser.create();
  await user.addTarget('Testowa', [SITE_HOST]);
  await signIn(serviceWorker, user);
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(1);

  const page = await context.newPage();
  const cdp = await context.newCDPSession(page);
  await cdp.send('ServiceWorker.enable');
  await cdp.send('ServiceWorker.stopAllWorkers');

  await page.goto(site);
  await expect(page).toHaveURL(/blocked\.html/);
});

test('debt shows on the badge', async ({ serviceWorker }) => {
  const user = await ApiUser.create();
  const state = await user.state();
  await signIn(serviceWorker, user, { ...state, profile: { ...state.profile, currentPoints: -30 }, hasPointDebt: true });
  await expect.poll(() => badgeText(serviceWorker)).toBe('-30');
});

test('logout removes all blocks and clears the badge', async ({ context, serviceWorker, site }) => {
  const user = await ApiUser.create();
  await user.addTarget('Testowa', [SITE_HOST]);
  await signIn(serviceWorker, user);
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(1);

  await putInStorage(serviceWorker, { 'fp:session': null, 'fp:state': null });
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(0);
  await expect.poll(() => badgeText(serviceWorker)).toBe('');

  const page = await context.newPage();
  await page.goto(site);
  await expect(page).toHaveTitle(SITE_TITLE);
});
