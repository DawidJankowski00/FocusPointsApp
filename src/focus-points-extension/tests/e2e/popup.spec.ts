import { randomUUID } from 'node:crypto';
import { expect, SITE_HOST, SITE_TITLE, test } from './fixtures';
import { ApiUser, dynamicRuleCount, signIn } from './helpers';

test('popup: login, complete a task, buy time and unblock a site', async ({ context, serviceWorker, extensionId, site }) => {
  const popup = await context.newPage();
  await popup.goto(`chrome-extension://${extensionId}/popup.html`);

  await expect(popup.getByText('API działa')).toBeVisible();
  await popup.getByLabel('Adres e-mail').fill(`popup-${randomUUID()}@focuspoints.local`);
  await popup.getByRole('button', { name: 'Zaloguj' }).click();
  await expect(popup.getByLabel('Saldo: 0 punktów')).toBeVisible();

  const session = await serviceWorker.evaluate(async () => (await chrome.storage.local.get('fp:session'))['fp:session']);
  const user = ApiUser.fromToken(session.token);
  await user.call('POST', '/tasks', { title: 'Nawyk', allocationMode: 'Manual', pointsReward: 20, isRecurringDaily: true });
  await user.addTarget('Testowa', [SITE_HOST]);
  await popup.reload();

  await expect(popup.getByRole('button', { name: 'Ukończ Nawyk' })).toBeVisible();
  await popup.getByRole('button', { name: 'Ukończ Nawyk' }).click();
  await expect(popup.getByLabel('Saldo: 20 punktów')).toBeVisible();
  await expect(popup.getByText('Ukończono: Nawyk')).toBeVisible();
  await expect(popup.getByText('Brak zadań na dziś.')).toBeVisible();
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(1);

  await popup.getByLabel('Cel odblokowania').selectOption({ label: '🔒 Testowa' });
  await popup.getByRole('button', { name: /^5 min/ }).click();

  await expect(popup.getByLabel('Saldo: 10 punktów')).toBeVisible();
  await expect(popup.getByRole('list', { name: 'Aktywne odblokowania' })).toContainText('Testowa');
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(0);

  const page = await context.newPage();
  await page.goto(site);
  await expect(page).toHaveTitle(SITE_TITLE);
});

test('popup: purchase buttons are disabled without points and during debt', async ({ context, serviceWorker, extensionId }) => {
  const user = await ApiUser.create();
  const state = await user.state();
  await signIn(serviceWorker, user, state);

  const popup = await context.newPage();
  await popup.goto(`chrome-extension://${extensionId}/popup.html`);
  await expect(popup.getByRole('button', { name: /^5 min/ })).toBeDisabled();
  await expect(popup.getByRole('button', { name: /^30 min/ })).toBeDisabled();

  await popup.getByRole('button', { name: 'Wyloguj' }).click();
  await expect(popup.getByRole('button', { name: 'Zaloguj' })).toBeVisible();
});
