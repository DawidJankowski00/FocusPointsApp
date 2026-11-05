import { useEffect, useState } from 'react';
import { browser } from 'wxt/browser';
import { Button, Card, ErrorBanner, Field, Input, SegmentedControl, Toggle } from '@/components/ui';
import { useAction } from '@/components/useAction';
import { updateSettings } from '@/lib/api/endpoints';
import type { RolloverMode, UserStateResponse } from '@/lib/api/types';
import { apiBaseUrlOverride, getApiBaseUrl } from '@/lib/config';

const ROLLOVER_DESCRIPTIONS: Record<RolloverMode, string> = {
  DailyReset: 'O północy niewykorzystane punkty przepadają. Dług i kary przechodzą na kolejny dzień.',
  WeekendHalfBank: 'Od poniedziałku do piątku połowa niewykorzystanych punktów trafia do banku weekendowego, dostępnego w sobotę i niedzielę.',
};

function ApiAddress() {
  const [value, setValue] = useState('');

  useEffect(() => {
    void getApiBaseUrl()
      .then(setValue)
      .catch(() => setValue(''));
  }, []);

  return (
    <div className="flex flex-wrap items-end gap-2">
      <div className="min-w-60 flex-1">
        <Field label="Adres API (zaawansowane)">
          <Input value={value} onChange={(event) => setValue(event.target.value)} />
        </Field>
      </div>
      <Button variant="secondary" onClick={() => void apiBaseUrlOverride.setValue(value.trim() || null)}>
        Zapisz adres
      </Button>
    </div>
  );
}

function IncognitoStatus() {
  const [allowed, setAllowed] = useState<boolean | null>(null);

  useEffect(() => {
    void browser.extension.isAllowedIncognitoAccess().then(setAllowed);
  }, []);

  if (allowed === null) {
    return null;
  }

  return allowed ? (
    <p className="text-sm text-emerald-300">Tryb incognito: blokowanie działa.</p>
  ) : (
    <ErrorBanner message="Tryb incognito omija blokady. Otwórz chrome://extensions, wybierz Szczegóły przy FocusPoints i włącz „Zezwalaj w trybie incognito”." />
  );
}

export function SettingsPage({ state, onLogout }: { state: UserStateResponse; onLogout: () => void }) {
  const { run, isBusy } = useAction();
  const { profile } = state;
  const [timeZone, setTimeZone] = useState(profile.timeZoneId);

  return (
    <section className="space-y-4">
      <h2 className="text-lg font-semibold">Ustawienia</h2>

      <Card className="space-y-2">
        <h3 className="font-medium">Wygasanie punktów</h3>
        <SegmentedControl<RolloverMode>
          label="Tryb wygasania punktów"
          value={profile.rolloverMode}
          options={[
            { value: 'DailyReset', label: 'Daily Reset' },
            { value: 'WeekendHalfBank', label: 'Weekend Half-Bank' },
          ]}
          onChange={(rolloverMode) => void run('rollover', () => updateSettings({ rolloverMode }))}
        />
        <p className="text-sm text-slate-300">{ROLLOVER_DESCRIPTIONS[profile.rolloverMode]}</p>
      </Card>

      <Card className="space-y-2">
        <h3 className="font-medium">Dług punktowy</h3>
        <Toggle
          label="Pozwól na dług punktowy (do -100 pkt)"
          checked={profile.allowNegativeBalance}
          disabled={isBusy}
          onChange={(allowNegativeBalance) => void run('debt', () => updateSettings({ allowNegativeBalance }))}
        />
      </Card>

      <Card className="space-y-2">
        <h3 className="font-medium">Strefa czasowa</h3>
        <div className="flex flex-wrap items-end gap-2">
          <div className="min-w-60 flex-1">
            <Field label="Identyfikator strefy" hint={`Przeglądarka: ${Intl.DateTimeFormat().resolvedOptions().timeZone}`}>
              <Input value={timeZone} onChange={(event) => setTimeZone(event.target.value)} />
            </Field>
          </div>
          <Button variant="secondary" disabled={isBusy || timeZone === profile.timeZoneId} onClick={() => void run('zone', () => updateSettings({ timeZoneId: timeZone.trim() }))}>
            Zapisz strefę
          </Button>
        </div>
      </Card>

      <Card className="space-y-3">
        <h3 className="font-medium">Rozszerzenie</h3>
        <IncognitoStatus />
        <ApiAddress />
      </Card>

      <Card className="flex flex-wrap items-center justify-between gap-2">
        <span className="text-sm text-slate-300">Konto: {profile.email ?? profile.userId}</span>
        <Button variant="secondary" onClick={onLogout}>
          Wyloguj
        </Button>
      </Card>
    </section>
  );
}
