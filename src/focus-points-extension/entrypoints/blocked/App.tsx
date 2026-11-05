import { useEffect, useState } from 'react';
import { LoginForm } from '@/components/LoginForm';
import { PointsBalance } from '@/components/PointsBalance';
import { PurchaseButtons } from '@/components/PurchaseButtons';
import { ToastProvider } from '@/components/Toast';
import { Badge, Button, Card, ErrorBanner, Spinner } from '@/components/ui';
import { useAction } from '@/components/useAction';
import { completeTask } from '@/lib/api/endpoints';
import type { BlockedTarget, TaskItem } from '@/lib/api/types';
import { isSessionValid } from '@/lib/auth/session';
import { waitForNoBlockingRule } from '@/lib/blocking/waitForRules';
import { openDashboard } from '@/lib/navigation';
import { nearestOpenTasks } from '@/lib/tasks/today';
import { useFocusState, useSession } from '@/lib/state/useFocusState';

const NEAREST_TASKS_LIMIT = 3;

function QuickTask({ task }: { task: TaskItem }) {
  const { run, isBusy } = useAction();

  return (
    <li className="flex items-center justify-between gap-2 rounded bg-surface p-2">
      <span className="min-w-0 truncate text-sm">{task.title}</span>
      <span className="flex shrink-0 items-center gap-2">
        <Badge tone="accent">+{task.pointsReward}</Badge>
        {task.isProject ? (
          <Button variant="ghost" onClick={() => void openDashboard('tasks')}>
            Otwórz
          </Button>
        ) : (
          <Button variant="success" busy={isBusy} aria-label={`Ukończ ${task.title}`} onClick={() => void run('complete', () => completeTask(task.id))}>
            ✓
          </Button>
        )}
      </span>
    </li>
  );
}

function BlockedScreen({ target }: { target: BlockedTarget }) {
  const { state, refresh } = useFocusState();

  useEffect(() => {
    void refresh();
  }, [refresh]);

  if (!state) {
    return <Spinner />;
  }

  async function goToSite() {
    // Reguła znika, gdy background przetworzy nowy stan; maks. 2 s, potem przechodzimy i tak.
    await waitForNoBlockingRule(target.id);
    location.href = `https://${target.domains[0]}/`;
  }

  const tasks = nearestOpenTasks(state.tasks, state.localDate, NEAREST_TASKS_LIMIT);

  return (
    <div className="space-y-5">
      <h1 className="text-2xl font-bold">🔒 {target.name} jest zablokowany</h1>
      <PointsBalance profile={state.profile} />

      <section aria-label="Kup dostęp" className="space-y-2">
        <h2 className="text-sm font-semibold text-slate-300">Kup dostęp</h2>
        <PurchaseButtons state={state} targetId={target.id} onPurchased={() => void goToSite()} />
      </section>

      <section aria-label="Zdobądź punkty" className="space-y-2">
        <div className="flex items-center justify-between gap-2">
          <h2 className="text-sm font-semibold text-slate-300">Zdobądź punkty</h2>
          <Button variant="secondary" onClick={() => void openDashboard('tasks')}>
            Otwórz panel
          </Button>
        </div>
        {tasks.length === 0 ? (
          <p className="text-sm text-slate-400">Brak otwartych zadań: dodaj je w panelu.</p>
        ) : (
          <ul className="space-y-1.5">
            {tasks.map((task) => (
              <QuickTask key={task.id} task={task} />
            ))}
          </ul>
        )}
      </section>
    </div>
  );
}

function Content() {
  const session = useSession();
  const { state, isLoading } = useFocusState();
  const [targetId] = useState(() => new URLSearchParams(location.search).get('target'));

  if (session === undefined || isLoading) {
    return <Spinner />;
  }

  if (!isSessionValid(session)) {
    return (
      <div className="space-y-3">
        <h1 className="text-xl font-bold">🔒 Strona zablokowana</h1>
        <p className="text-sm text-slate-300">Zaloguj się, aby zobaczyć swoje punkty.</p>
        <LoginForm />
      </div>
    );
  }

  const target = state?.blockedTargets.find((candidate) => candidate.id === targetId);
  if (!target) {
    return <ErrorBanner message="Ta blokada już nie istnieje. Odśwież stronę, którą chcesz otworzyć." />;
  }

  return <BlockedScreen target={target} />;
}

export default function App() {
  return (
    <ToastProvider>
      <main className="mx-auto mt-12 w-full max-w-md px-4">
        <Card className="p-5">
          <Content />
        </Card>
      </main>
    </ToastProvider>
  );
}
