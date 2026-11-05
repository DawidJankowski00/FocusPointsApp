import { chromium, test as base, type BrowserContext, type Worker } from '@playwright/test';
import http from 'node:http';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const extensionPath = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../.output/chrome-mv3');

/** Strona docelowa blokady: localtest.me jest kierowane na lokalny serwer, testy nie zależą od Internetu. */
export const SITE_HOST = 'blocked.localtest.me';
export const SITE_PORT = 4321;
export const SITE_URL = `http://${SITE_HOST}:${SITE_PORT}/`;
export const SITE_TITLE = 'Strona docelowa';

const hostResolverRules = '--host-resolver-rules=MAP *.localtest.me 127.0.0.1';

/**
 * Domyślnie Chromium z Playwrighta. E2E_CHANNEL=chrome używa zainstalowanego Chrome na tymczasowym
 * profilu: markowy Chrome ignoruje --load-extension, więc rozszerzenie ładujemy przez CDP.
 */
async function launchWithExtension(): Promise<BrowserContext> {
  if (process.env.E2E_CHANNEL !== 'chrome') {
    return chromium.launchPersistentContext('', {
      channel: 'chromium',
      headless: true,
      args: [`--disable-extensions-except=${extensionPath}`, `--load-extension=${extensionPath}`, hostResolverRules],
    });
  }

  const context = await chromium.launchPersistentContext('', {
    channel: 'chrome',
    headless: true,
    ignoreDefaultArgs: ['--disable-extensions'],
    args: ['--enable-unsafe-extension-debugging', hostResolverRules],
  });
  const session = await context.browser()!.newBrowserCDPSession();
  await session.send('Extensions.loadUnpacked' as never, { path: extensionPath } as never);
  await session.detach();
  return context;
}

type Fixtures = {
  context: BrowserContext;
  serviceWorker: Worker;
  extensionId: string;
  site: string;
};

export const test = base.extend<Fixtures>({
  // eslint-disable-next-line no-empty-pattern
  context: async ({}, provide) => {
    const context = await launchWithExtension();
    await provide(context);
    await context.close();
  },
  serviceWorker: async ({ context }, provide) => {
    const worker = context.serviceWorkers()[0] ?? (await context.waitForEvent('serviceworker'));
    await provide(worker);
  },
  extensionId: async ({ serviceWorker }, provide) => {
    await provide(new URL(serviceWorker.url()).host);
  },
  // eslint-disable-next-line no-empty-pattern
  site: async ({}, provide) => {
    const server = http.createServer((_request, response) => {
      response.setHeader('content-type', 'text/html; charset=utf-8');
      response.end(`<!doctype html><title>${SITE_TITLE}</title><h1>${SITE_TITLE}</h1>`);
    });
    await new Promise<void>((resolve) => server.listen(SITE_PORT, '127.0.0.1', resolve));
    await provide(SITE_URL);
    server.closeAllConnections();
    await new Promise((resolve) => server.close(resolve));
  },
});

export const expect = test.expect;
