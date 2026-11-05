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

/** Reguły DNR działają tylko dla nowych nawigacji: już otwarte karty przekierowujemy sami. */
export async function enforceOpenTabs(targets: BlockedTarget[]): Promise<void> {
  if (targets.length === 0) {
    return;
  }

  const tabs = await browser.tabs.query({});
  for (const tab of tabs) {
    const hostname = hostnameOf(tab.url);
    if (tab.id === undefined || hostname === null) {
      continue;
    }

    const target = targets.find((candidate) => candidate.domains.some((domain) => domainMatches(hostname, domain)));
    if (target) {
      await browser.tabs.update(tab.id, {
        url: browser.runtime.getURL(blockedPagePath(target.id) as '/blocked.html'),
      });
    }
  }
}
