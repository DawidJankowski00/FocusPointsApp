import { expect, test } from './fixtures';

const EXPECTED_EXTENSION_ID = 'hdafoddcnggpnhlbdnldpdnbkigileck';

test('loads with a stable id and no manifest errors', async ({ extensionId }) => {
  expect(extensionId).toBe(EXPECTED_EXTENSION_ID);
});

test('popup opens with the dark theme', async ({ context, extensionId }) => {
  const page = await context.newPage();
  await page.goto(`chrome-extension://${extensionId}/popup.html`);

  await expect(page.getByText('FocusPoints').first()).toBeVisible();
  const background = await page.evaluate(() => getComputedStyle(document.body).backgroundColor);
  expect(background).toBe('rgb(15, 23, 42)');
});

test('dashboard and blocked pages are built', async ({ context, extensionId }) => {
  const page = await context.newPage();
  for (const file of ['dashboard.html', 'blocked.html']) {
    const response = await page.goto(`chrome-extension://${extensionId}/${file}`);
    expect(response?.ok()).toBe(true);
  }
});
