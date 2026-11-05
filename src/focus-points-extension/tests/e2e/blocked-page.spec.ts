import { expect, SITE_HOST, SITE_TITLE, test } from './fixtures';
import { ApiUser, dynamicRuleCount, putInStorage, putState, signIn } from './helpers';

test('full flow: blocked site, finish a task, buy time, reach the site, blocked again on expiry', async ({ context, serviceWorker, site }) => {
  const user = await ApiUser.create();
  const targetId = await user.addTarget('Testowa', [SITE_HOST]);
  await user.call('POST', '/tasks', { title: 'Szybkie zadanie', allocationMode: 'Manual', pointsReward: 10 });
  await signIn(serviceWorker, user);
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(1);

  const page = await context.newPage();
  await page.goto(site);
  await expect(page.getByRole('heading', { name: '🔒 Testowa jest zablokowany' })).toBeVisible();
  await expect(page.getByLabel('Saldo: 0 punktów')).toBeVisible();
  await expect(page.getByRole('button', { name: /^5 min/ })).toBeDisabled();

  await page.getByRole('button', { name: 'Ukończ Szybkie zadanie' }).click();
  await expect(page.getByLabel('Saldo: 10 punktów')).toBeVisible();

  const redirect = page.waitForRequest(`https://${SITE_HOST}/`);
  await page.getByRole('button', { name: /^5 min/ }).click();
  await redirect;
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(0);

  // Docelowy adres to https bez portu; lokalny serwer testowy działa na http.
  const visit = await context.newPage();
  await visit.goto(site);
  await expect(visit).toHaveTitle(SITE_TITLE);

  const state = await user.state();
  expect(state.profile.currentPoints).toBe(0);
  const session = state.activeUnlocks.find((unlock) => unlock.targetId === targetId)!;

  await putState(serviceWorker, {
    ...state,
    activeUnlocks: [{ ...session, expiresAtUtc: new Date(Date.now() + 2000).toISOString() }],
    serverUtcNow: new Date().toISOString(),
  });
  await expect(visit).toHaveURL(new RegExp(`blocked\\.html\\?target=${targetId}`), { timeout: 15_000 });
});

test('debt disables purchases on the blocked page', async ({ context, serviceWorker, extensionId }) => {
  const user = await ApiUser.create();
  const targetId = await user.addTarget('Testowa', [SITE_HOST]);
  const state = await user.state();
  await signIn(serviceWorker, user, state);

  const page = await context.newPage();
  await page.route('**/api/state', (route) => route.abort());
  await page.goto(`chrome-extension://${extensionId}/blocked.html?target=${targetId}`);
  await putState(serviceWorker, { ...state, profile: { ...state.profile, currentPoints: -30 }, hasPointDebt: true });

  await expect(page.getByText('Odpracuj 30 pkt, aby odblokować sklep.')).toBeVisible();
  await expect(page.getByRole('button', { name: /^5 min/ })).toBeDisabled();
});

test('signed out or unknown target shows a clear message', async ({ context, serviceWorker, extensionId }) => {
  const page = await context.newPage();
  await page.goto(`chrome-extension://${extensionId}/blocked.html?target=brak`);
  await expect(page.getByRole('button', { name: 'Zaloguj' })).toBeVisible();

  const user = await ApiUser.create();
  await signIn(serviceWorker, user);
  await expect(page.getByText('Ta blokada już nie istnieje.')).toBeVisible();

  await putInStorage(serviceWorker, { 'fp:session': null, 'fp:state': null });
  await expect(page.getByRole('button', { name: 'Zaloguj' })).toBeVisible();
});
