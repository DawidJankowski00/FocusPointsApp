import { useState } from 'react';
import { Badge, Button, Card, ConfirmDialog, EmptyState, Field, Input, NumberInput, ProgressBar, SegmentedControl, Textarea, Toggle } from '@/components/ui';
import { useAction } from '@/components/useAction';
import { completeSubtask, completeTask, deleteTask, updateTask } from '@/lib/api/endpoints';
import type { PointsAllocationMode, TaskItem, UserStateResponse } from '@/lib/api/types';
import { isOverdue, isTaskDone } from '@/lib/tasks/today';
import { CreateTaskForm } from './CreateTaskForm';

type Filter = 'open' | 'done' | 'all';

const MODE_ICONS: Record<PointsAllocationMode, { icon: string; label: string }> = {
  Manual: { icon: '✍️', label: 'Ręcznie' },
  TimeBased: { icon: '⏱️', label: 'Według czasu' },
  AiEstimated: { icon: '✨', label: 'AI' },
};

function EditTaskDialog({ task, onClose }: { task: TaskItem; onClose: () => void }) {
  const { run, isBusy } = useAction();
  const [title, setTitle] = useState(task.title);
  const [description, setDescription] = useState(task.description ?? '');
  const [due, setDue] = useState(task.dueDateLocal ?? '');
  const [penaltyEnabled, setPenaltyEnabled] = useState(task.isPenaltyEnabled);
  const [penalty, setPenalty] = useState<number | null>(task.isPenaltyEnabled ? task.penaltyPoints : null);

  async function save() {
    const response = await run('save', () =>
      updateTask(task.id, {
        title,
        description,
        dueDateLocal: due || null,
        clearDueDate: !due,
        isPenaltyEnabled: penaltyEnabled,
        penaltyPoints: penaltyEnabled ? penalty : null,
      }),
    );
    if (response) {
      onClose();
    }
  }

  return (
    <div className="fixed inset-0 z-40 flex items-center justify-center bg-black/60 p-4">
      <div role="dialog" aria-modal="true" aria-label="Edycja zadania" className="w-full max-w-md space-y-3 rounded-lg border border-surface-border bg-surface-card p-4">
        <h3 className="font-semibold">Edycja zadania</h3>
        <Field label="Tytuł">
          <Input value={title} onChange={(event) => setTitle(event.target.value)} />
        </Field>
        <Field label="Opis">
          <Textarea rows={2} value={description} onChange={(event) => setDescription(event.target.value)} />
        </Field>
        {!task.isRecurringDaily && (
          <Field label="Termin">
            <Input type="date" value={due} onChange={(event) => setDue(event.target.value)} />
          </Field>
        )}
        <Toggle label="Kara za niewykonanie" checked={penaltyEnabled} onChange={setPenaltyEnabled} />
        {penaltyEnabled && (
          <Field label="Kara (pkt)" hint="Puste pole oznacza 50% nagrody.">
            <NumberInput value={penalty} onValueChange={setPenalty} />
          </Field>
        )}
        <p className="text-xs text-slate-400">Punktów nagrody nie można zmienić po utworzeniu zadania.</p>
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={onClose}>
            Anuluj
          </Button>
          <Button busy={isBusy} onClick={() => void save()}>
            Zapisz
          </Button>
        </div>
      </div>
    </div>
  );
}

function ProjectChecklist({ task }: { task: TaskItem }) {
  const { run, busyKey } = useAction();
  const done = task.subtasks.filter((subtask) => subtask.isCompleted).length;

  return (
    <div className="space-y-2">
      <ProgressBar value={done} max={task.subtasks.length} label={`Postęp projektu ${task.title}`} />
      <p className="text-xs text-slate-400">
        {done}/{task.subtasks.length} ukończone (+{task.completionBonusPoints} pkt premii na końcu)
      </p>
      <ul className="space-y-1">
        {task.subtasks.map((subtask) => (
          <li key={subtask.id} className="flex items-center gap-2 text-sm">
            <input
              type="checkbox"
              aria-label={`Ukończ podzadanie ${subtask.title}`}
              checked={subtask.isCompleted}
              disabled={subtask.isCompleted || busyKey !== null}
              onChange={() => void run(subtask.id, () => completeSubtask(task.id, subtask.id))}
              className="h-4 w-4 accent-success"
            />
            <span className={`min-w-0 flex-1 truncate ${subtask.isCompleted ? 'text-slate-500 line-through' : ''}`}>{subtask.title}</span>
            <Badge tone="accent">+{subtask.pointsReward}</Badge>
          </li>
        ))}
      </ul>
    </div>
  );
}

function TaskCard({ task, localDate }: { task: TaskItem; localDate: string }) {
  const { run, busyKey } = useAction();
  const [editing, setEditing] = useState(false);
  const [confirmingDelete, setConfirmingDelete] = useState(false);
  const [showingJustification, setShowingJustification] = useState(false);
  const done = isTaskDone(task);
  const mode = MODE_ICONS[task.allocationMode];

  return (
    <Card className="space-y-2">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0 flex-1">
          <h4 className={`font-medium ${done ? 'text-slate-500 line-through' : ''}`}>{task.title}</h4>
          {task.description && <p className="truncate text-sm text-slate-400">{task.description}</p>}
        </div>
        <div className="flex flex-wrap items-center gap-1">
          <span title={mode.label} aria-label={`Tryb: ${mode.label}`}>
            {mode.icon}
          </span>
          <Badge tone="accent">+{task.pointsReward} pkt</Badge>
          {task.difficultyLevel && <Badge>{task.difficultyLevel}</Badge>}
          {task.isPenaltyEnabled && <Badge tone="danger">💀 -{task.penaltyPoints} pkt</Badge>}
          {task.dueDateLocal && <Badge tone={isOverdue(task, localDate) ? 'danger' : 'neutral'}>{task.dueDateLocal}</Badge>}
        </div>
      </div>

      {task.isProject && <ProjectChecklist task={task} />}

      {task.aiJustification && showingJustification && <p className="rounded bg-surface p-2 text-sm text-slate-300">{task.aiJustification}</p>}

      <div className="flex flex-wrap gap-2">
        {!task.isProject && !done && (
          <Button variant="success" busy={busyKey === 'complete'} onClick={() => void run('complete', () => completeTask(task.id))}>
            ✓ Ukończ
          </Button>
        )}
        {task.aiJustification && (
          <Button variant="ghost" onClick={() => setShowingJustification(!showingJustification)}>
            Uzasadnienie AI
          </Button>
        )}
        <Button variant="ghost" aria-label={`Edytuj ${task.title}`} onClick={() => setEditing(true)}>
          Edytuj
        </Button>
        <Button variant="ghost" aria-label={`Usuń ${task.title}`} onClick={() => setConfirmingDelete(true)}>
          Usuń
        </Button>
      </div>

      {editing && <EditTaskDialog task={task} onClose={() => setEditing(false)} />}
      {confirmingDelete && (
        <ConfirmDialog
          title="Usunąć zadanie?"
          message={`„${task.title}” zniknie bez zwrotu punktów i bez kary.`}
          confirmLabel="Usuń"
          busy={busyKey === 'delete'}
          onCancel={() => setConfirmingDelete(false)}
          onConfirm={() => void run('delete', () => deleteTask(task.id)).then(() => setConfirmingDelete(false))}
        />
      )}
    </Card>
  );
}

function TaskGroup({ title, tasks, localDate }: { title: string; tasks: TaskItem[]; localDate: string }) {
  if (tasks.length === 0) {
    return null;
  }

  return (
    <section aria-label={title} className="space-y-2">
      <h3 className="text-sm font-semibold text-slate-300">{title}</h3>
      {tasks.map((task) => (
        <TaskCard key={task.id} task={task} localDate={localDate} />
      ))}
    </section>
  );
}

export function TasksPage({ state }: { state: UserStateResponse }) {
  const [filter, setFilter] = useState<Filter>('open');
  const [creating, setCreating] = useState(false);

  const visible = state.tasks.filter((task) => filter === 'all' || isTaskDone(task) === (filter === 'done'));

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-lg font-semibold">Zadania</h2>
        {!creating && <Button onClick={() => setCreating(true)}>+ Nowe zadanie</Button>}
      </div>

      {creating && <CreateTaskForm onClose={() => setCreating(false)} />}

      <SegmentedControl
        label="Filtr zadań"
        value={filter}
        options={[
          { value: 'open', label: 'Do zrobienia' },
          { value: 'done', label: 'Ukończone' },
          { value: 'all', label: 'Wszystkie' },
        ]}
        onChange={setFilter}
      />

      {visible.length === 0 && <EmptyState>Brak zadań w tym widoku.</EmptyState>}
      <TaskGroup title="Cykliczne" tasks={visible.filter((task) => task.isRecurringDaily && !task.isProject)} localDate={state.localDate} />
      <TaskGroup title="Jednorazowe" tasks={visible.filter((task) => !task.isRecurringDaily && !task.isProject)} localDate={state.localDate} />
      <TaskGroup title="Projekty" tasks={visible.filter((task) => task.isProject)} localDate={state.localDate} />
    </div>
  );
}
