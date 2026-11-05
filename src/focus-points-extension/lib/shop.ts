import type { BlockedTarget, UserStateResponse } from '@/lib/api/types';
import { GLOBAL_TARGET_ID } from '@/lib/constants';
import { unlockCost } from '@/lib/points/preview';

export interface PurchaseOption {
  id: string;
  label: string;
}

export function purchaseOptions(targets: BlockedTarget[]): PurchaseOption[] {
  return [
    { id: GLOBAL_TARGET_ID, label: '🌐 Wszystkie blokady' },
    ...targets.filter((target) => target.isEnabled).map((target) => ({ id: target.id, label: `🔒 ${target.name}` })),
  ];
}

/** Powód, dla którego zakup jest niemożliwy, albo null. Serwer i tak sprawdza to samo. */
export function purchaseBlocker(state: UserStateResponse, minutes: number): string | null {
  if (state.profile.currentPoints < 0) {
    return 'Masz dług punktowy – najpierw odpracuj go zadaniami.';
  }

  const missing = unlockCost(minutes) - state.profile.currentPoints;
  return missing > 0 ? `Brakuje ${missing} pkt.` : null;
}

export function unlockLabel(targetId: string, targets: BlockedTarget[]): string {
  if (targetId === GLOBAL_TARGET_ID) {
    return '🌐 Wszystkie blokady';
  }

  return targets.find((target) => target.id === targetId)?.name ?? 'Usunięta blokada';
}

/** Pozostały czas jako m:ss lub h:mm:ss. */
export function formatRemaining(remainingMs: number): string {
  const totalSeconds = Math.max(0, Math.ceil(remainingMs / 1000));
  const hours = Math.floor(totalSeconds / 3600);
  const minutes = Math.floor((totalSeconds % 3600) / 60);
  const seconds = String(totalSeconds % 60).padStart(2, '0');
  return hours > 0 ? `${hours}:${String(minutes).padStart(2, '0')}:${seconds}` : `${minutes}:${seconds}`;
}
