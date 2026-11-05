import { purchaseUnlock } from '@/lib/api/endpoints';
import type { ActionResponse, UserStateResponse } from '@/lib/api/types';
import { SHOP_PACKAGES_MINUTES } from '@/lib/constants';
import { unlockCost } from '@/lib/points/preview';
import { purchaseBlocker } from '@/lib/shop';
import { Button } from './ui';
import { useAction } from './useAction';

interface PurchaseButtonsProps {
  state: UserStateResponse;
  targetId: string;
  onPurchased?: (response: ActionResponse) => void;
}

export function PurchaseButtons({ state, targetId, onPurchased }: PurchaseButtonsProps) {
  const { run, busyKey, isBusy } = useAction();

  async function buy(minutes: number) {
    const response = await run(`buy-${minutes}`, () => purchaseUnlock({ targetId, minutes }));
    if (response) {
      onPurchased?.(response);
    }
  }

  return (
    <div className="grid grid-cols-3 gap-2">
      {SHOP_PACKAGES_MINUTES.map((minutes) => {
        const blocker = purchaseBlocker(state, minutes);
        return (
          <Button
            key={minutes}
            variant="secondary"
            title={blocker ?? undefined}
            disabled={blocker !== null || isBusy}
            busy={busyKey === `buy-${minutes}`}
            onClick={() => void buy(minutes)}
            className="flex-col !gap-0"
          >
            <span>{minutes} min</span>
            <span className="text-xs font-normal text-slate-300">{unlockCost(minutes)} pkt</span>
          </Button>
        );
      })}
    </div>
  );
}
