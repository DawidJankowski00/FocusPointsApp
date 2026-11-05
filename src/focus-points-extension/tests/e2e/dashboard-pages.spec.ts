import { expect, SITE_HOST, SITE_TITLE, test } from './fixtures';
import { ApiUser, dynamicRuleCount, putState, signIn } from './helpers';

test('shop: buys a package and custom minutes, extending the session', async ({ context, serviceWorker, extensionId }) => {
  const user = await ApiUser.create();
  await user.givePoints(50);
  await signIn(serviceWorker, user);
  const page = await context.newPage();
  await page.goto(`chrome-extension://${extensionId}/dashboard.html#shop`);

  await page.getByRole('button', { name: /^5 min/ }).click();
  await expect(page.getByLabel('Saldo: 40 punktów')).toBeVisible();
  await expect(page.getByRole('list', { name: 'Aktywne odblokowania' })).toContainText('Wszystkie blokady');

  await page.getByLabel('Własna liczba minut').fill('10');
  await expect(page.getByText('Koszt: 20 pkt')).toBeVisible();
  await page.getByRole('button', { name: 'Kup', exact: true }).click();
  await expect(page.getByLabel('Saldo: 20 punktów')).toBeVisible();
  await expect(page.getByRole('list', { name: 'Aktywne odblokowania' }).getByRole('listitem')).toHaveCount(1);

  await page.getByLabel('Własna liczba minut').fill('121');
  await expect(page.getByRole('button', { name: 'Kup', exact: true })).toBeDisabled();
  await page.getByLabel('Własna liczba minut').fill('11');
  await expect(page.getByText('Brakuje 2 pkt.')).toBeVisible();
});

test('shop: debt disables purchases', async ({ context, serviceWorker, extensionId }) => {
  const user = await ApiUser.create();
  const state = await user.state();
  await signIn(serviceWorker, user, state);
  const page = await context.newPage();
  await page.route('**/api/state', (route) => route.abort());
  await page.goto(`chrome-extension://${extensionId}/dashboard.html#shop`);
  await putState(serviceWorker, { ...state, profile: { ...state.profile, currentPoints: -30 }, hasPointDebt: true });

  await expect(page.getByText('Masz dług punktowy: najpierw odpracuj 30 pkt zadaniami.')).toBeVisible();
  await expect(page.getByRole('button', { name: /^5 min/ })).toBeDisabled();
});

test('targets: preset blocks immediately, toggle and delete remove the block', async ({ context, serviceWorker, extensionId, site }) => {
  const user = await ApiUser.create();
  await signIn(serviceWorker, user);
  const page = await context.newPage();
  await page.goto(`chrome-extension://${extensionId}/dashboard.html#targets`);

  await page.getByRole('button', { name: '+ YouTube' }).click();
  await expect(page.getByRole('heading', { name: 'YouTube' })).toBeVisible();
  await expect(page.getByRole('button', { name: '+ YouTube' })).toBeHidden();
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(1);

  await page.getByRole('button', { name: '+ Nowa blokada' }).click();
  await page.getByLabel('Nazwa').fill('Testowa');
  await page.getByLabel('Domeny').fill(`https://${SITE_HOST}/x, zla!domena`);
  await expect(page.getByText(`Zablokujemy: ${SITE_HOST}`)).toBeVisible();
  await expect(page.getByText('Odrzucone: zla!domena')).toBeVisible();
  await page.getByRole('button', { name: 'Zapisz blokadę' }).click();
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(2);

  const visit = await context.newPage();
  await visit.goto(site);
  await expect(visit).toHaveURL(/blocked\.html/);

  await page.getByRole('switch', { name: 'Blokada Testowa włączona' }).click();
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(1);
  await expect(page.getByText('osłabia Twoje postanowienie')).toBeVisible();
  await visit.goto(site);
  await expect(visit).toHaveTitle(SITE_TITLE);

  await page.getByRole('button', { name: 'Usuń YouTube' }).click();
  await page.getByRole('dialog', { name: 'Usunąć blokadę?' }).getByRole('button', { name: 'Usuń' }).click();
  await expect.poll(() => dynamicRuleCount(serviceWorker)).toBe(0);
});

test('settings and history', async ({ context, serviceWorker, extensionId }) => {
  const user = await ApiUser.create();
  await user.givePoints(20);
  await signIn(serviceWorker, user);
  const page = await context.newPage();
  await page.goto(`chrome-extension://${extensionId}/dashboard.html#settings`);

  await page.getByRole('radio', { name: 'Weekend Half-Bank' }).click();
  await expect(page.getByText('Bank weekendowy: 0 pkt')).toBeVisible();

  await page.getByLabel('Identyfikator strefy').fill('Nie/Istnieje');
  await page.getByRole('button', { name: 'Zapisz strefę' }).click();
  await expect(page.getByRole('alert').filter({ hasText: 'Nie/Istnieje' })).toBeVisible();

  await page.getByLabel('Identyfikator strefy').fill('Europe/Warsaw');
  await page.getByRole('button', { name: 'Zapisz strefę' }).click();
  await expect(page.getByRole('button', { name: 'Zapisz strefę' })).toBeDisabled();
  expect((await user.state()).profile.timeZoneId).toBe('Europe/Warsaw');

  await expect(page.getByText('Tryb incognito omija blokady')).toBeVisible();

  await page.getByRole('link', { name: 'Historia' }).click();
  const list = page.getByRole('list', { name: 'Operacje' });
  await expect(list).toContainText('Ukończono: Punkty 20');
  await expect(list).toContainText('+20');

  await page.getByLabel('Typ operacji').selectOption({ label: 'Kara' });
  await expect(page.getByText('Brak operacji w tym widoku.')).toBeVisible();

  await page.getByRole('link', { name: 'Ustawienia' }).click();
  await page.getByRole('button', { name: 'Wyloguj' }).click();
  await expect(page.getByRole('button', { name: 'Zaloguj' })).toBeVisible();
});
