import { useEffect, useState } from 'react';
import { ActiveUnlocks } from '@/components/ActiveUnlocks';
import { LoginForm } from '@/components/LoginForm';
import { PointsBalance } from '@/components/PointsBalance';
import { PurchaseButtons } from '@/components/PurchaseButtons';
import { ToastProvider } from '@/components/Toast';
import { Badge, Button, Card, EmptyState, ErrorBanner, ProgressBar, Select, Spinner } from '@/components/ui';
import { useAction } from '@/components/useAction';
import { completeTask } from '@/lib/api/endpoints';
import type { TaskItem, UserStateResponse } from '@/lib/api/types';
import { logout } from '@/lib/auth/localDevLogin';
import { isSessionValid } from '@/lib/auth/session';
import { GLOBAL_TARGET_ID } from '@/lib/constants';
import { openDashboard } from '@/lib/navigation';
import { purchaseOptions } from '@/lib/shop';
import { tasksForToday } from '@/lib/tasks/today';
import { useFocusState, useSession } from '@/lib/state/useFocusState';

const TODAY_LIMIT = 5;

function TodayTask({ task }: { task: TaskItem }) {
  const { run, isBusy } = useAction();

  if (task.isProject) {
    const done = task.subtasks.filter((subtask) => subtask.isCompleted).length;
    return (
      <li className="space-y-1 rounded bg-surface p-2">
        <div className="flex items-center justify-between gap-2">
          <span className="truncate text-sm">{task.title}</span>
          <Button variant="ghost" onClick={() => void openDashboard('tasks')} aria-label={`Otwórz projekt ${task.title}`}>
            Otwórz
          </Button>
        </div>
        <ProgressBar value={done} max={task.subtasks.length} label={`Postęp projektu ${task.title}`} />
      </li>
    );
  }

  return (
    <li className="flex items-center justify-between gap-2 rounded bg-surface p-2">
      <span className="min-w-0 truncate text-sm">{task.title}</span>
      <span className="flex shrink-0 items-center gap-2">
        <Badge tone="accent">+{task.pointsReward}</Badge>
        <Button
          variant="success"
          busy={isBusy}
          aria-label={`Ukończ ${task.title}`}
          onClick={() => void run('complete', () => completeTask(task.id))}
        >
          ✓
        </Button>
      </span>
    </li>
  );
}

function Today({ state }: { state: UserStateResponse }) {
  const tasks = tasksForToday(state.tasks, state.localDate);

  return (
    <section aria-label="Na dziś" className="space-y-2">
      <h2 className="text-sm font-semibold text-slate-300">Na dziś</h2>
      {tasks.length === 0 ? (
        <EmptyState>Brak zadań na dziś.</EmptyState>
      ) : (
        <ul className="space-y-1.5">
          {tasks.slice(0, TODAY_LIMIT).map((task) => (
            <TodayTask key={task.id} task={task} />
          ))}
        </ul>
      )}
    </section>
  );
}

function QuickShop({ state, clockOffsetMs }: { state: UserStateResponse; clockOffsetMs: number }) {
  const [targetId, setTargetId] = useState<string>(GLOBAL_TARGET_ID);
  const options = purchaseOptions(state.blockedTargets);
  const selected = options.some((option) => option.id === targetId) ? targetId : GLOBAL_TARGET_ID;

  return (
    <section aria-label="Szybki zakup" className="space-y-2">
      <h2 className="text-sm font-semibold text-slate-300">Szybki zakup</h2>
      <Select aria-label="Cel odblokowania" value={selected} onChange={(event) => setTargetId(event.target.value)}>
        {options.map((option) => (
          <option key={option.id} value={option.id}>
            {option.label}
          </option>
        ))}
      </Select>
      <PurchaseButtons state={state} targetId={selected} />
      <ActiveUnlocks state={state} clockOffsetMs={clockOffsetMs} />
    </section>
  );
}

function SignedIn() {
  const { state, clockOffsetMs, lastSyncError, isStale, refresh } = useFocusState();

  useEffect(() => {
    void refresh();
  }, [refresh]);

  if (!state) {
    return lastSyncError ? <ErrorBanner message={lastSyncError} onRetry={() => void refresh()} /> : <Spinner />;
  }

  return (
    <div className="space-y-4">
      <PointsBalance profile={state.profile} />
      {lastSyncError && <ErrorBanner message={lastSyncError} onRetry={() => void refresh()} />}
      <Today state={state} />
      <QuickShop state={state} clockOffsetMs={clockOffsetMs} />
      <footer className="flex items-center justify-between gap-2 border-t border-surface-border pt-2">
        <Button variant="secondary" onClick={() => void openDashboard()}>
          Otwórz panel
        </Button>
        <span title={isStale ? 'Dane starsze niż 2 minuty' : 'Dane aktualne'} className={`h-2 w-2 rounded-full ${isStale ? 'bg-amber-500' : 'bg-success'}`} />
        <Button variant="ghost" onClick={() => void logout()}>
          Wyloguj
        </Button>
      </footer>
    </div>
  );
}

export default function App() {
  const session = useSession();

  return (
    <ToastProvider>
      <main className="w-[380px] space-y-3 p-4">
        <h1 className="text-lg font-bold">FocusPoints</h1>
        {session === undefined ? (
          <Spinner />
        ) : isSessionValid(session) ? (
          <SignedIn />
        ) : (
          <Card>
            <LoginForm />
          </Card>
        )}
      </main>
    </ToastProvider>
  );
}
