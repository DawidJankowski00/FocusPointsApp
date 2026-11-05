import type { UserStateResponse } from '@/lib/api/types';

export function TargetsPage({ state }: { state: UserStateResponse }) {
  return <h2 className="text-lg font-semibold">Blokady ({state.blockedTargets.length})</h2>;
}
