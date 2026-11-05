import { Badge, Button, Card, ErrorBanner, Field, Input, NumberInput, SegmentedControl, Select, Slider, Textarea, Toggle } from '@/components/ui';
import type { PointsAllocationMode } from '@/lib/api/types';
import {
  DESCRIPTION_MAX_LENGTH,
  MANUAL_POINTS_MAX,
  MANUAL_POINTS_MIN,
  PENALTY_POINTS_MAX,
  PENALTY_POINTS_MIN,
  POINTS_PER_MINUTE,
  TIME_BASED_MINUTES_MAX,
  TIME_BASED_MINUTES_MIN,
  TITLE_MAX_LENGTH,
} from '@/lib/constants';
import { timeBasedPoints } from '@/lib/points/preview';
import { bonusPreview, penaltyPreview, rewardPreview, subtaskPoints } from '@/lib/tasks/createTaskForm';
import { useCreateTaskForm } from './useCreateTaskForm';

const MODES: { value: PointsAllocationMode; label: string }[] = [
  { value: 'Manual', label: 'Ręcznie' },
  { value: 'TimeBased', label: 'Według czasu' },
  { value: 'AiEstimated', label: '✨ Wyceń z AI' },
];

export function CreateTaskForm({ onClose }: { onClose: () => void }) {
  const form = useCreateTaskForm(onClose);
  const { values, errors, set } = form;
  const hasSubtasks = values.subtasks.length > 0;
  const reward = rewardPreview(values);

  return (
    <Card className="space-y-4">
      <div className="flex items-center justify-between">
        <h3 className="font-semibold">Nowe zadanie</h3>
        <Button variant="ghost" onClick={onClose}>
          Zamknij
        </Button>
      </div>

      <Field label="Tytuł" hint={`${values.title.length}/${TITLE_MAX_LENGTH}`} error={errors.title}>
        <Input maxLength={TITLE_MAX_LENGTH} value={values.title} onChange={(event) => set('title', event.target.value)} />
      </Field>

      <Field label="Opis" hint={`${values.description.length}/${DESCRIPTION_MAX_LENGTH}`} error={errors.description}>
        <Textarea rows={2} maxLength={DESCRIPTION_MAX_LENGTH} value={values.description} onChange={(event) => set('description', event.target.value)} />
      </Field>

      <div className="flex flex-wrap items-end gap-4">
        <SegmentedControl
          label="Typ zadania"
          value={values.isRecurringDaily ? 'daily' : 'oneOff'}
          options={[
            { value: 'oneOff', label: 'Jednorazowe' },
            { value: 'daily', label: 'Codzienne' },
          ]}
          onChange={(kind) => set('isRecurringDaily', kind === 'daily')}
        />
        {!values.isRecurringDaily && (
          <Field label="Termin">
            <Input type="date" value={values.dueDateLocal} onChange={(event) => set('dueDateLocal', event.target.value)} />
          </Field>
        )}
      </div>

      <div className="space-y-2">
        <SegmentedControl label="Tryb punktów" value={values.mode} options={MODES} onChange={(mode) => set('mode', mode)} />

        {values.mode === 'Manual' && !hasSubtasks && (
          <Field label="Nagroda (pkt)" error={errors.points}>
            <NumberInput min={MANUAL_POINTS_MIN} max={MANUAL_POINTS_MAX} value={values.points} onValueChange={(points) => set('points', points)} />
          </Field>
        )}

        {values.mode === 'TimeBased' && !hasSubtasks && (
          <div className="space-y-1">
            <Slider label="Szacowany czas" min={TIME_BASED_MINUTES_MIN} max={TIME_BASED_MINUTES_MAX} step={5} value={values.minutes} onValueChange={(minutes) => set('minutes', minutes)} />
            <p className="text-sm text-slate-300">
              {values.minutes} min → {timeBasedPoints(values.minutes)} pkt → {Math.floor(timeBasedPoints(values.minutes) / POINTS_PER_MINUTE)} min odblokowania
            </p>
            {errors.minutes && <p className="text-xs text-rose-400">{errors.minutes}</p>}
          </div>
        )}

        {values.mode === 'AiEstimated' && (
          <div className="space-y-2">
            <div className="flex flex-wrap items-center gap-3">
              <Button variant="secondary" busy={form.estimating} onClick={() => void form.estimate()}>
                ✨ Wyceń
              </Button>
              <Toggle label="Rozbij na podzadania" checked={values.splitIntoSubtasks} onChange={(split) => set('splitIntoSubtasks', split)} />
            </div>
            {errors.estimate && <p className="text-xs text-rose-400">{errors.estimate}</p>}
            {values.estimate && (
              <div aria-label="Wynik wyceny" className="space-y-1 rounded bg-surface p-2 text-sm">
                <p className="flex flex-wrap gap-1.5">
                  <Badge tone="accent">{values.estimate.suggestedPoints} pkt</Badge>
                  <Badge>{values.estimate.estimatedMinutes} min</Badge>
                  <Badge>{values.estimate.difficulty}</Badge>
                  <Badge>{values.estimate.provider}</Badge>
                </p>
                <p className="text-slate-300">{values.estimate.justification}</p>
              </div>
            )}
          </div>
        )}
      </div>

      <div className="space-y-2">
        <div className="flex items-center justify-between">
          <h4 className="text-sm font-medium text-slate-300">Podzadania (zamieniają zadanie w projekt)</h4>
          <Button variant="secondary" onClick={form.addSubtask}>
            + Dodaj
          </Button>
        </div>
        {values.subtasks.map((subtask, index) => (
          <div key={subtask.key} className="flex flex-wrap items-center gap-1.5">
            <Input
              aria-label={`Tytuł podzadania ${index + 1}`}
              className="!w-auto min-w-40 flex-1"
              value={subtask.title}
              onChange={(event) => form.updateSubtask(subtask.key, { title: event.target.value })}
            />
            <NumberInput
              aria-label={`Wartość podzadania ${index + 1}`}
              className="!w-20"
              value={subtask.value}
              onValueChange={(value) => form.updateSubtask(subtask.key, { value })}
            />
            <Select
              aria-label={`Jednostka podzadania ${index + 1}`}
              className="!w-20"
              value={subtask.unit}
              onChange={(event) => form.updateSubtask(subtask.key, { unit: event.target.value as 'points' | 'minutes' })}
            >
              <option value="points">pkt</option>
              <option value="minutes">min</option>
            </Select>
            <span className="w-14 text-xs text-slate-400">= {subtaskPoints(subtask)} pkt</span>
            <Button variant="ghost" aria-label={`Przesuń w górę podzadanie ${index + 1}`} onClick={() => form.moveSubtask(subtask.key, -1)}>
              ↑
            </Button>
            <Button variant="ghost" aria-label={`Przesuń w dół podzadanie ${index + 1}`} onClick={() => form.moveSubtask(subtask.key, 1)}>
              ↓
            </Button>
            <Button variant="ghost" aria-label={`Usuń podzadanie ${index + 1}`} onClick={() => form.removeSubtask(subtask.key)}>
              ✕
            </Button>
          </div>
        ))}
        {hasSubtasks && (
          <p className="text-sm text-slate-300">
            Suma: {reward} pkt, premia za ukończenie: +{bonusPreview(values)} pkt
          </p>
        )}
        {errors.subtasks && <p className="text-xs text-rose-400">{errors.subtasks}</p>}
      </div>

      <div className="space-y-2">
        <Toggle label="Kara za niewykonanie 💀" checked={values.penaltyEnabled} onChange={(enabled) => set('penaltyEnabled', enabled)} />
        {values.penaltyEnabled && (
          <Field label="Kara (pkt)" hint="Puste pole oznacza 50% nagrody." error={errors.penaltyPoints}>
            <NumberInput
              min={PENALTY_POINTS_MIN}
              max={PENALTY_POINTS_MAX}
              placeholder={String(penaltyPreview(values))}
              value={values.penaltyPoints}
              onValueChange={(points) => set('penaltyPoints', points)}
            />
          </Field>
        )}
        {values.penaltyEnabled && !values.isRecurringDaily && !values.dueDateLocal && (
          <ErrorBanner message="Kara wymaga terminu: bez niego nie zostanie naliczona." />
        )}
      </div>

      <Button busy={form.submitting} onClick={() => void form.submit()}>
        Utwórz zadanie
      </Button>
    </Card>
  );
}
