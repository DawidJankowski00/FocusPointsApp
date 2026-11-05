import { useCallback, useEffect, useState } from 'react';
import { EmptyState, ErrorBanner, Field, Select, Spinner } from '@/components/ui';
import { getHistory } from '@/lib/api/endpoints';
import type { LedgerEntry, LedgerEntryType } from '@/lib/api/types';
import { stateItem } from '@/lib/state/store';

const HISTORY_DAYS = 7;

const TYPE_INFO: Record<LedgerEntryType, { icon: string; label: string }> = {
  TaskCompleted: { icon: '✅', label: 'Ukończone zadanie' },
  SubtaskCompleted: { icon: '☑️', label: 'Ukończone podzadanie' },
  ProjectBonus: { icon: '🏆', label: 'Premia za projekt' },
  UnlockPurchased: { icon: '🔓', label: 'Zakup odblokowania' },
  DailyPointsExpired: { icon: '🌙', label: 'Wygasłe punkty' },
  WeekendBankDeposit: { icon: '🏦', label: 'Wpłata do banku' },
  WeekendBankRelease: { icon: '🎉', label: 'Uwolnienie banku' },
  Penalty: { icon: '💀', label: 'Kara' },
};

export function HistoryPage() {
  const [entries, setEntries] = useState<LedgerEntry[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [type, setType] = useState<LedgerEntryType | 'all'>('all');

  const load = useCallback(async () => {
    try {
      setEntries((await getHistory(HISTORY_DAYS)).entries);
      setError(null);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Nie udało się pobrać historii.');
    }
  }, []);

  useEffect(() => {
    void load();
    return stateItem.watch(() => void load());
  }, [load]);

  const visible = entries?.filter((entry) => type === 'all' || entry.type === type) ?? [];

  return (
    <section className="space-y-4">
      <h2 className="text-lg font-semibold">Historia punktów</h2>
      <p className="text-sm text-slate-300">Ostatnie {HISTORY_DAYS} dni.</p>

      <div className="max-w-xs">
        <Field label="Typ operacji">
          <Select value={type} onChange={(event) => setType(event.target.value as LedgerEntryType | 'all')}>
            <option value="all">Wszystkie</option>
            {Object.entries(TYPE_INFO).map(([value, info]) => (
              <option key={value} value={value}>
                {info.label}
              </option>
            ))}
          </Select>
        </Field>
      </div>

      {error && <ErrorBanner message={error} onRetry={() => void load()} />}
      {!entries && !error && <Spinner />}
      {entries && visible.length === 0 && <EmptyState>Brak operacji w tym widoku.</EmptyState>}

      <ul aria-label="Operacje" className="space-y-1.5">
        {visible.map((entry) => (
          <li key={entry.id} className="flex flex-wrap items-center gap-2 rounded-md bg-surface-card px-3 py-2 text-sm">
            <span title={TYPE_INFO[entry.type].label} aria-label={TYPE_INFO[entry.type].label}>
              {TYPE_INFO[entry.type].icon}
            </span>
            <span className="min-w-0 flex-1 truncate">{entry.description}</span>
            <span className={`font-medium tabular-nums ${entry.pointsDelta < 0 ? 'text-rose-300' : 'text-emerald-300'}`}>
              {entry.pointsDelta > 0 ? '+' : '−'}
              {Math.abs(entry.pointsDelta)}
            </span>
            <span className="w-20 text-right text-xs text-slate-400">saldo {entry.balanceAfter}</span>
            <time className="text-xs text-slate-400" dateTime={entry.createdAtUtc}>
              {new Date(entry.createdAtUtc).toLocaleString('pl-PL', { dateStyle: 'short', timeStyle: 'short' })}
            </time>
          </li>
        ))}
      </ul>
    </section>
  );
}
