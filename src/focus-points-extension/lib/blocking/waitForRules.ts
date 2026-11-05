import { browser } from 'wxt/browser';
import { blockedPagePath, type DnrRule } from './rules';

const TIMEOUT_MS = 2000;
const POLL_MS = 100;

/** Strona UI czeka, aż background zdejmie regułę celu. Działa poza Service Workerem, więc timer jest dozwolony. */
export async function waitForNoBlockingRule(targetId: string): Promise<void> {
  const path = blockedPagePath(targetId);
  const deadline = Date.now() + TIMEOUT_MS;

  while (Date.now() < deadline) {
    const rules = (await browser.declarativeNetRequest.getDynamicRules()) as unknown as DnrRule[];
    if (!rules.some((rule) => rule.action.redirect.extensionPath === path)) {
      return;
    }

    await new Promise((resolve) => window.setTimeout(resolve, POLL_MS));
  }
}
