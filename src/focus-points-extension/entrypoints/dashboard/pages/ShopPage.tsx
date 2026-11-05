import type { UserStateResponse } from '@/lib/api/types';

export function ShopPage({ state }: { state: UserStateResponse; clockOffsetMs: number }) {
  return <h2 className="text-lg font-semibold">Sklep ({state.profile.currentPoints} pkt)</h2>;
}
