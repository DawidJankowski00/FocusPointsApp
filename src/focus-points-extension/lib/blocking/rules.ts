import type { BlockedTarget, UnlockSession, UserStateResponse } from '@/lib/api/types';
import { GLOBAL_TARGET_ID } from '@/lib/constants';

export interface DnrRule {
  id: number;
  priority: number;
  condition: { requestDomains: string[]; resourceTypes: ['main_frame'] };
  action: { type: 'redirect'; redirect: { extensionPath: string } };
}

export interface RuleIdMap {
  next: number;
  byTarget: Record<string, number>;
}

export const EMPTY_RULE_IDS: RuleIdMap = { next: 1, byTarget: {} };

function isUnlocked(targetId: string, sessions: UnlockSession[], nowMs: number): boolean {
  return sessions.some(
    (session) =>
      (session.targetId === targetId || session.targetId === GLOBAL_TARGET_ID) && Date.parse(session.expiresAtUtc) > nowMs,
  );
}

/** Włączone cele z domeną i bez aktywnego odblokowania. nowMs to czas serwera. */
export function computeBlockedTargets(state: UserStateResponse, nowMs: number): BlockedTarget[] {
  return state.blockedTargets.filter(
    (target) => target.isEnabled && target.domains.length > 0 && !isUnlocked(target.id, state.activeUnlocks, nowMs),
  );
}

/** Stabilne numery reguł (DNR wymaga liczb). Identyfikatory usuniętych celów nie wracają do użycia. */
export function assignRuleIds(targetIds: string[], current: RuleIdMap): RuleIdMap {
  const byTarget: Record<string, number> = {};
  let { next } = current;

  for (const targetId of targetIds) {
    byTarget[targetId] = current.byTarget[targetId] ?? next++;
  }

  return { next, byTarget };
}

export function blockedPagePath(targetId: string): string {
  return `/blocked.html?target=${encodeURIComponent(targetId)}`;
}

export function buildRules(targets: BlockedTarget[], ruleIds: RuleIdMap): DnrRule[] {
  return targets.map((target) => ({
    id: ruleIds.byTarget[target.id]!,
    priority: 1,
    // requestDomains obejmuje też subdomeny.
    condition: { requestDomains: target.domains, resourceTypes: ['main_frame'] },
    action: { type: 'redirect', redirect: { extensionPath: blockedPagePath(target.id) } },
  }));
}

function canonical(rule: DnrRule): string {
  return JSON.stringify([rule.id, rule.priority, rule.condition.requestDomains, rule.action.redirect.extensionPath]);
}

/** Minimalna liczba zmian; zmieniona reguła to usunięcie i dodanie z tym samym id. */
export function diffRules(current: DnrRule[], desired: DnrRule[]): { removeRuleIds: number[]; addRules: DnrRule[] } {
  const currentById = new Map(current.map((rule) => [rule.id, canonical(rule)]));
  const desiredById = new Map(desired.map((rule) => [rule.id, canonical(rule)]));

  return {
    removeRuleIds: current
      .filter((rule) => desiredById.get(rule.id) !== canonical(rule))
      .map((rule) => rule.id),
    addRules: desired.filter((rule) => currentById.get(rule.id) !== canonical(rule)),
  };
}
