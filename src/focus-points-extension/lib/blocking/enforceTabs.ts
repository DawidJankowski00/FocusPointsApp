import { browser } from 'wxt/browser';
import type { BlockedTarget } from '@/lib/api/types';
import { domainMatches } from '@/lib/domain/normalize';
import { blockedPagePath } from './rules';

function hostnameOf(url: string | undefined): string | null {
  if (!url) {
    return null;
  }

  try {
    const parsed = new URL(url);
    return parsed.protocol === 'http:' || parsed.protocol === 'https:' ? parsed.hostname : null;
  } catch {
    return null;
  }
}

/** Przekierowuje kartę, jeśli jej adres należy do zablokowanego celu. */
export async function enforceTab(tabId: number, url: string | undefined, targets: BlockedTarget[]): Promise<void> {
  const hostname = hostnameOf(url);
  if (hostname === null) {
    return;
  }

  const target = targets.find((candidate) => candidate.domains.some((domain) => domainMatches(hostname, domain)));
  if (target) {
    await browser.tabs.update(tabId, {
      url: browser.runtime.getURL(blockedPagePath(target.id) as '/blocked.html'),
    });
  }
}

/** Reguły DNR działają tylko dla nowych nawigacji: już otwarte karty przekierowujemy sami. */
export async function enforceOpenTabs(targets: BlockedTarget[]): Promise<void> {
  if (targets.length === 0) {
    return;
  }

  const tabs = await browser.tabs.query({});
  for (const tab of tabs) {
    if (tab.id !== undefined) {
      await enforceTab(tab.id, tab.url, targets);
    }
  }
}
