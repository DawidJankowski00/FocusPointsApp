import { Button } from '@/components/ui';
import type { UserStateResponse } from '@/lib/api/types';

export function SettingsPage({ state, onLogout }: { state: UserStateResponse; onLogout: () => void }) {
  return (
    <section className="space-y-3">
      <h2 className="text-lg font-semibold">Ustawienia</h2>
      <p className="text-sm text-slate-300">{state.profile.email}</p>
      <Button variant="secondary" onClick={onLogout}>
        Wyloguj
      </Button>
    </section>
  );
}
