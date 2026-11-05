import { browser } from 'wxt/browser';
import { storage } from 'wxt/storage';
import { getValidSession } from '@/lib/auth/session';
import { serverNow } from '@/lib/state/serverClock';
import { stateItem } from '@/lib/state/store';
import { clearExpiryAlarms, scheduleExpiryAlarms } from './alarms';
import { updateBadge } from './badge';
import { enforceOpenTabs } from './enforceTabs';
import {
  assignRuleIds,
  buildRules,
  computeBlockedTargets,
  diffRules,
  EMPTY_RULE_IDS,
  type DnrRule,
  type RuleIdMap,
} from './rules';

const ruleIdsItem = storage.defineItem<RuleIdMap>('local:fp:ruleIds', { fallback: EMPTY_RULE_IDS });

// Typy polyfilla nie opisują reguł redirect z requestDomains.
interface DnrApi {
  getDynamicRules(): Promise<DnrRule[]>;
  updateDynamicRules(options: { removeRuleIds: number[]; addRules: DnrRule[] }): Promise<void>;
}

const dnr = () => browser.declarativeNetRequest as unknown as DnrApi;

async function applyOnce(): Promise<void> {
  const session = await getValidSession();
  const stored = await stateItem.getValue();
  const current = await dnr().getDynamicRules();

  if (!session || !stored) {
    // Brak sesji oznacza brak blokowania.
    await dnr().updateDynamicRules({ removeRuleIds: current.map((rule) => rule.id), addRules: [] });
    await clearExpiryAlarms();
    await updateBadge(null);
    return;
  }

  const nowMs = serverNow(stored.clockOffsetMs);
  const blocked = computeBlockedTargets(stored.state, nowMs);
  const ruleIds = assignRuleIds(
    stored.state.blockedTargets.map((target) => target.id),
    await ruleIdsItem.getValue(),
  );
  await ruleIdsItem.setValue(ruleIds);

  const { removeRuleIds, addRules } = diffRules(current, buildRules(blocked, ruleIds));
  if (removeRuleIds.length > 0 || addRules.length > 0) {
    await dnr().updateDynamicRules({ removeRuleIds, addRules });
  }

  await scheduleExpiryAlarms(stored.state.activeUnlocks, stored.clockOffsetMs, nowMs);
  await updateBadge(stored);

  // Nowa reguła oznacza nową blokadę: otwarte karty też muszą ją odczuć.
  if (addRules.length > 0) {
    const newlyBlockedIds = new Set(addRules.map((rule) => rule.id));
    await enforceOpenTabs(blocked.filter((target) => newlyBlockedIds.has(ruleIds.byTarget[target.id]!)));
  }
}

let queue: Promise<void> = Promise.resolve();

/** Wywołania idą kolejno: dwa szybkie zdarzenia nie mogą równolegle modyfikować reguł. */
export function applyBlockingFromStorage(): Promise<void> {
  queue = queue.then(applyOnce, applyOnce);
  return queue;
}
