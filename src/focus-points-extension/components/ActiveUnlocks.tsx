import type { UserStateResponse } from '@/lib/api/types';
import { formatRemaining, unlockLabel } from '@/lib/shop';
import { serverNow } from '@/lib/state/serverClock';
import { useNow } from './useNow';

export function ActiveUnlocks({ state, clockOffsetMs }: { state: UserStateResponse; clockOffsetMs: number }) {
  const now = serverNow(clockOffsetMs, useNow());
  const active = state.activeUnlocks.filter((session) => Date.parse(session.expiresAtUtc) > now);

  if (active.length === 0) {
    return null;
  }

  return (
    <ul aria-label="Aktywne odblokowania" className="space-y-1">
      {active.map((session) => (
        <li key={session.id} className="flex justify-between gap-2 rounded bg-surface px-2 py-1 text-sm">
          <span className="truncate">{unlockLabel(session.targetId, state.blockedTargets)}</span>
          <span className="tabular-nums text-success">{formatRemaining(Date.parse(session.expiresAtUtc) - now)}</span>
        </li>
      ))}
    </ul>
  );
}
