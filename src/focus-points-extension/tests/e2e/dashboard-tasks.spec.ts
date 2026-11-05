import type { Page } from '@playwright/test';
import { expect, test } from './fixtures';
import { ApiUser, signIn } from './helpers';

async function openDashboard(page: Page, extensionId: string) {
  await page.goto(`chrome-extension://${extensionId}/dashboard.html#tasks`);
  await expect(page.getByRole('heading', { name: 'Zadania' })).toBeVisible();
}

test('creates a task in each mode with server points', async ({ context, serviceWorker, extensionId }) => {
  const user = await ApiUser.create();
  await signIn(serviceWorker, user);
  const page = await context.newPage();
  await openDashboard(page, extensionId);

  await page.getByRole('button', { name: '+ Nowe zadanie' }).click();
  await page.getByLabel('Tytuł').fill('Reczne');
  await page.getByLabel('Nagroda (pkt)').fill('25');
  await page.getByRole('button', { name: 'Utwórz zadanie' }).click();
  await expect(page.getByRole('region', { name: 'Jednorazowe' })).toContainText('+25 pkt');

  await page.getByRole('button', { name: '+ Nowe zadanie' }).click();
  await page.getByLabel('Tytuł').fill('Czasowe');
  await page.getByRole('radio', { name: 'Według czasu' }).click();
  await expect(page.getByText('30 min → 20 pkt → 10 min odblokowania')).toBeVisible();
  await page.getByRole('radio', { name: 'Codzienne' }).click();
  await page.getByRole('button', { name: 'Utwórz zadanie' }).click();
  await expect(page.getByRole('region', { name: 'Cykliczne' })).toContainText('+20 pkt');

  await page.getByRole('button', { name: '+ Nowe zadanie' }).click();
  await page.getByLabel('Tytuł').fill('Przygotować raport kwartalny');
  await page.getByRole('radio', { name: '✨ Wyceń z AI' }).click();
  await page.getByRole('button', { name: 'Utwórz zadanie' }).click();
  await expect(page.getByText('Najpierw wyceń zadanie.')).toBeVisible();
  await page.getByRole('button', { name: '✨ Wyceń' }).click();
  const estimate = page.getByLabel('Wynik wyceny');
  await expect(estimate).toContainText('36 pkt');
  await expect(estimate).toContainText('HeuristicLocal');
  await page.getByRole('button', { name: 'Utwórz zadanie' }).click();
  await expect(page.getByRole('region', { name: 'Jednorazowe' })).toContainText('+36 pkt');

  const state = await user.state();
  expect(state.tasks.map((t) => t.pointsReward).sort((a, b) => a - b)).toEqual([20, 25, 36]);
});

test('AI project: suggested subtasks, checklist, bonus and balance', async ({ context, serviceWorker, extensionId }) => {
  const user = await ApiUser.create();
  await signIn(serviceWorker, user);
  const page = await context.newPage();
  await openDashboard(page, extensionId);

  await page.getByRole('button', { name: '+ Nowe zadanie' }).click();
  await page.getByLabel('Tytuł').fill('Przygotować raport kwartalny');
  await page.getByRole('radio', { name: '✨ Wyceń z AI' }).click();
  await page.getByRole('switch', { name: 'Rozbij na podzadania' }).click();
  await page.getByRole('button', { name: '✨ Wyceń' }).click();
  await expect(page.getByLabel('Tytuł podzadania 3')).toHaveValue('Weryfikacja');
  await page.getByLabel('Tytuł podzadania 1').fill('Zebrać dane');
  await expect(page.getByText('Suma: 36 pkt, premia za ukończenie: +10 pkt')).toBeVisible();
  await page.getByRole('button', { name: 'Utwórz zadanie' }).click();

  const projects = page.getByRole('region', { name: 'Projekty' });
  await expect(projects).toContainText('Zebrać dane');
  await expect(projects).toContainText('0/3 ukończone (+10 pkt premii na końcu)');

  await page.getByLabel('Ukończ podzadanie Zebrać dane').click();
  await expect(page.getByLabel('Saldo: 7 punktów')).toBeVisible();
  await page.getByLabel('Ukończ podzadanie Realizacja').click();
  await expect(page.getByLabel('Saldo: 29 punktów')).toBeVisible();
  await page.getByLabel('Ukończ podzadanie Weryfikacja').click();
  await expect(page.getByLabel('Saldo: 46 punktów')).toBeVisible();
  await expect(page.getByText('Projekt ukończony! +10 pkt premii')).toBeVisible();

  await page.getByRole('radio', { name: 'Ukończone' }).click();
  await expect(page.getByRole('region', { name: 'Projekty' })).toContainText('3/3 ukończone');
});

test('edit, penalty badge and delete', async ({ context, serviceWorker, extensionId }) => {
  const user = await ApiUser.create();
  await user.call('POST', '/tasks', { title: 'Stare', allocationMode: 'Manual', pointsReward: 30 });
  await signIn(serviceWorker, user);
  const page = await context.newPage();
  await openDashboard(page, extensionId);

  await page.getByRole('button', { name: 'Edytuj Stare' }).click();
  const dialog = page.getByRole('dialog', { name: 'Edycja zadania' });
  await dialog.getByLabel('Tytuł').fill('Nowe');
  await dialog.getByRole('switch', { name: 'Kara za niewykonanie' }).click();
  await dialog.getByRole('button', { name: 'Zapisz' }).click();
  await expect(page.getByText('💀 -15 pkt')).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Nowe' })).toBeVisible();

  await page.getByRole('button', { name: 'Usuń Nowe' }).click();
  await page.getByRole('dialog', { name: 'Usunąć zadanie?' }).getByRole('button', { name: 'Usuń' }).click();
  await expect(page.getByText('Brak zadań w tym widoku.')).toBeVisible();
});
