import type { UserProfile } from '@/lib/api/types';

export function PointsBalance({ profile }: { profile: UserProfile }) {
  const inDebt = profile.currentPoints < 0;

  return (
    <div className="space-y-1">
      <div className="flex items-baseline gap-1.5" aria-label={`Saldo: ${profile.currentPoints} punktów`}>
        <span className={`text-3xl font-bold tabular-nums ${inDebt ? 'text-debt' : 'text-indigo-300'}`}>
          {inDebt && <span aria-hidden="true">💀 </span>}
          {profile.currentPoints}
        </span>
        <span className="text-sm text-slate-400">pkt</span>
      </div>
      {profile.rolloverMode === 'WeekendHalfBank' && (
        <p className="text-xs text-slate-400">🏦 Bank weekendowy: {profile.weekendBankPoints} pkt</p>
      )}
      {inDebt && (
        <p className="text-xs text-rose-300">Odpracuj {-profile.currentPoints} pkt, aby odblokować sklep.</p>
      )}
    </div>
  );
}
