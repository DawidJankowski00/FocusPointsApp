import { useState } from 'react';
import { Badge, Button, Card, ConfirmDialog, EmptyState, Field, Input, Toggle } from '@/components/ui';
import { useAction } from '@/components/useAction';
import { createTarget, deleteTarget, updateTarget } from '@/lib/api/endpoints';
import type { BlockedTarget, UserStateResponse } from '@/lib/api/types';
import { TARGET_NAME_MAX_LENGTH } from '@/lib/constants';
import { normalizeDomain } from '@/lib/domain/normalize';
import { parseDomainInput, TARGET_PRESETS } from '@/lib/targets/presets';

interface TargetDraft {
  id: string | null;
  name: string;
  domains: string;
  androidPackageName: string;
}

const EMPTY_DRAFT: TargetDraft = { id: null, name: '', domains: '', androidPackageName: '' };

function TargetForm({ draft, onClose }: { draft: TargetDraft; onClose: () => void }) {
  const { run, isBusy } = useAction();
  const [name, setName] = useState(draft.name);
  const [domains, setDomains] = useState(draft.domains);
  const [androidPackageName, setAndroidPackageName] = useState(draft.androidPackageName);

  const parsed = parseDomainInput(domains, normalizeDomain);
  const canSubmit = name.trim().length > 0 && (parsed.accepted.length > 0 || androidPackageName.trim().length > 0);

  async function submit() {
    const body = { name: name.trim(), domains: parsed.accepted, androidPackageName: androidPackageName.trim() };
    const response = await run('save', () =>
      draft.id ? updateTarget(draft.id, body) : createTarget({ ...body, androidPackageName: body.androidPackageName || null }),
    );
    if (response) {
      onClose();
    }
  }

  return (
    <Card className="space-y-3">
      <h3 className="font-semibold">{draft.id ? 'Edycja blokady' : 'Nowa blokada'}</h3>
      <Field label="Nazwa">
        <Input maxLength={TARGET_NAME_MAX_LENGTH} value={name} onChange={(event) => setName(event.target.value)} />
      </Field>
      <Field
        label="Domeny"
        hint={parsed.accepted.length > 0 ? `Zablokujemy: ${parsed.accepted.join(', ')}` : 'Oddziel domeny przecinkiem lub spacją.'}
        error={parsed.rejected.length > 0 ? `Odrzucone: ${parsed.rejected.join(', ')}` : null}
      >
        <Input value={domains} placeholder="youtube.com, youtu.be" onChange={(event) => setDomains(event.target.value)} />
      </Field>
      <Field label="Pakiet Android (opcjonalnie)">
        <Input value={androidPackageName} placeholder="com.google.android.youtube" onChange={(event) => setAndroidPackageName(event.target.value)} />
      </Field>
      <div className="flex gap-2">
        <Button disabled={!canSubmit} busy={isBusy} onClick={() => void submit()}>
          Zapisz blokadę
        </Button>
        <Button variant="secondary" onClick={onClose}>
          Anuluj
        </Button>
      </div>
    </Card>
  );
}

function TargetRow({ target, onEdit }: { target: BlockedTarget; onEdit: () => void }) {
  const { run, isBusy, busyKey } = useAction();
  const [confirmingDelete, setConfirmingDelete] = useState(false);

  return (
    <Card className="space-y-2">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h4 className="font-medium">{target.name}</h4>
        <Toggle
          label={`Blokada ${target.name} włączona`}
          checked={target.isEnabled}
          disabled={isBusy}
          onChange={(isEnabled) => void run('toggle', () => updateTarget(target.id, { isEnabled }))}
        />
      </div>
      <div className="flex flex-wrap gap-1">
        {target.domains.map((domain) => (
          <Badge key={domain}>{domain}</Badge>
        ))}
        {target.androidPackageName && <Badge tone="accent">📱 {target.androidPackageName}</Badge>}
      </div>
      {!target.isEnabled && <p className="text-xs text-amber-300">Wyłączenie blokady nie kosztuje punktów, ale osłabia Twoje postanowienie.</p>}
      <div className="flex gap-2">
        <Button variant="ghost" aria-label={`Edytuj ${target.name}`} onClick={onEdit}>
          Edytuj
        </Button>
        <Button variant="ghost" aria-label={`Usuń ${target.name}`} onClick={() => setConfirmingDelete(true)}>
          Usuń
        </Button>
      </div>
      {confirmingDelete && (
        <ConfirmDialog
          title="Usunąć blokadę?"
          message={`„${target.name}” przestanie być blokowane, a aktywne odblokowania tego celu znikną.`}
          confirmLabel="Usuń"
          busy={busyKey === 'delete'}
          onCancel={() => setConfirmingDelete(false)}
          onConfirm={() => void run('delete', () => deleteTarget(target.id)).then(() => setConfirmingDelete(false))}
        />
      )}
    </Card>
  );
}

export function TargetsPage({ state }: { state: UserStateResponse }) {
  const { run, isBusy } = useAction();
  const [draft, setDraft] = useState<TargetDraft | null>(null);

  const existing = new Set(state.blockedTargets.map((target) => target.name.toLowerCase()));
  const presets = TARGET_PRESETS.filter((preset) => !existing.has(preset.name.toLowerCase()));

  return (
    <section className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-lg font-semibold">Blokowane strony</h2>
        {!draft && <Button onClick={() => setDraft(EMPTY_DRAFT)}>+ Nowa blokada</Button>}
      </div>

      {presets.length > 0 && (
        <section aria-label="Szybkie presety" className="flex flex-wrap items-center gap-2">
          <span className="text-sm text-slate-300">Szybkie presety:</span>
          {presets.map((preset) => (
            <Button key={preset.name} variant="secondary" disabled={isBusy} onClick={() => void run(preset.name, () => createTarget(preset))}>
              + {preset.name}
            </Button>
          ))}
        </section>
      )}

      {draft && <TargetForm key={draft.id ?? 'new'} draft={draft} onClose={() => setDraft(null)} />}

      {state.blockedTargets.length === 0 && !draft && <EmptyState>Nie masz jeszcze żadnych blokad.</EmptyState>}
      {state.blockedTargets.map((target) => (
        <TargetRow
          key={target.id}
          target={target}
          onEdit={() =>
            setDraft({
              id: target.id,
              name: target.name,
              domains: target.domains.join(', '),
              androidPackageName: target.androidPackageName ?? '',
            })
          }
        />
      ))}
    </section>
  );
}
