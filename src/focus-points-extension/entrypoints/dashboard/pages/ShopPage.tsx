import { useState } from 'react';
import { ActiveUnlocks } from '@/components/ActiveUnlocks';
import { PurchaseButtons } from '@/components/PurchaseButtons';
import { Button, Card, EmptyState, Field, NumberInput, Select } from '@/components/ui';
import { useAction } from '@/components/useAction';
import { purchaseUnlock } from '@/lib/api/endpoints';
import type { UserStateResponse } from '@/lib/api/types';
import { GLOBAL_TARGET_ID, POINTS_PER_MINUTE, UNLOCK_MINUTES_MAX, UNLOCK_MINUTES_MIN } from '@/lib/constants';
import { unlockCost } from '@/lib/points/preview';
import { purchaseBlocker, purchaseOptions } from '@/lib/shop';

function CustomPurchase({ state, targetId }: { state: UserStateResponse; targetId: string }) {
  const { run, isBusy } = useAction();
  const [minutes, setMinutes] = useState<number | null>(10);

  const valid = minutes !== null && Number.isInteger(minutes) && minutes >= UNLOCK_MINUTES_MIN && minutes <= UNLOCK_MINUTES_MAX;
  const blocker = valid ? purchaseBlocker(state, minutes) : `Podaj od ${UNLOCK_MINUTES_MIN} do ${UNLOCK_MINUTES_MAX} minut.`;

  return (
    <div className="flex flex-wrap items-end gap-2">
      <Field label="Własna liczba minut" hint={blocker ?? (valid ? `Koszt: ${unlockCost(minutes)} pkt` : undefined)}>
        <NumberInput className="!w-32" min={UNLOCK_MINUTES_MIN} max={UNLOCK_MINUTES_MAX} value={minutes} onValueChange={setMinutes} />
      </Field>
      <Button disabled={blocker !== null} busy={isBusy} onClick={() => void run('custom', () => purchaseUnlock({ targetId, minutes: minutes! }))}>
        Kup
      </Button>
    </div>
  );
}

export function ShopPage({ state, clockOffsetMs }: { state: UserStateResponse; clockOffsetMs: number }) {
  const [targetId, setTargetId] = useState<string>(GLOBAL_TARGET_ID);
  const options = purchaseOptions(state.blockedTargets);
  const selected = options.some((option) => option.id === targetId) ? targetId : GLOBAL_TARGET_ID;
  const debt = state.profile.currentPoints < 0;
  const hasActiveUnlocks = state.activeUnlocks.length > 0;

  return (
    <section className="space-y-4">
      <h2 className="text-lg font-semibold">Sklep z czasem</h2>
      <p className="text-sm text-slate-300">{POINTS_PER_MINUTE} punkty = 1 minuta dostępu.</p>

      {debt && <EmptyState>Masz dług punktowy: najpierw odpracuj {-state.profile.currentPoints} pkt zadaniami.</EmptyState>}

      <Card className="space-y-3">
        <Field label="Cel odblokowania">
          <Select value={selected} onChange={(event) => setTargetId(event.target.value)}>
            {options.map((option) => (
              <option key={option.id} value={option.id}>
                {option.label}
              </option>
            ))}
          </Select>
        </Field>
        {options.length === 1 && <p className="text-xs text-slate-400">Nie masz jeszcze żadnych blokad: dodaj je w sekcji Blokady.</p>}
        <PurchaseButtons state={state} targetId={selected} />
        <CustomPurchase state={state} targetId={selected} />
      </Card>

      <section aria-label="Sesje" className="space-y-2">
        <h3 className="text-sm font-semibold text-slate-300">Aktywne odblokowania</h3>
        {hasActiveUnlocks ? <ActiveUnlocks state={state} clockOffsetMs={clockOffsetMs} /> : <EmptyState>Brak aktywnych odblokowań.</EmptyState>}
        <p className="text-xs text-slate-400">Kolejny zakup dla tego samego celu przedłuża trwającą sesję.</p>
      </section>
    </section>
  );
}
