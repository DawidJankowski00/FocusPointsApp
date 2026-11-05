import { useEffect, useState, type ReactNode } from 'react';
import { LoginForm } from '@/components/LoginForm';
import { PointsBalance } from '@/components/PointsBalance';
import { ToastProvider } from '@/components/Toast';
import { Card, ErrorBanner, Spinner } from '@/components/ui';
import { logout } from '@/lib/auth/localDevLogin';
import { isSessionValid } from '@/lib/auth/session';
import type { DashboardSection } from '@/lib/navigation';
import { useFocusState, useSession } from '@/lib/state/useFocusState';
import { HistoryPage } from './pages/HistoryPage';
import { SettingsPage } from './pages/SettingsPage';
import { ShopPage } from './pages/ShopPage';
import { TargetsPage } from './pages/TargetsPage';
import { TasksPage } from './pages/TasksPage';

const SECTIONS: { id: DashboardSection; label: string; icon: string }[] = [
  { id: 'tasks', label: 'Zadania', icon: '✅' },
  { id: 'shop', label: 'Sklep', icon: '🛒' },
  { id: 'targets', label: 'Blokady', icon: '🔒' },
  { id: 'settings', label: 'Ustawienia', icon: '⚙️' },
  { id: 'history', label: 'Historia', icon: '📜' },
];

function sectionFromHash(): DashboardSection {
  const hash = location.hash.slice(1);
  return SECTIONS.find((section) => section.id === hash)?.id ?? 'tasks';
}

function Centered({ children }: { children: ReactNode }) {
  return <main className="mx-auto mt-16 w-full max-w-sm px-4">{children}</main>;
}

function Workspace() {
  const [section, setSection] = useState(sectionFromHash);
  const focus = useFocusState();
  const { state, clockOffsetMs, isStale, lastSyncError, refresh } = focus;

  useEffect(() => {
    const onHashChange = () => setSection(sectionFromHash());
    window.addEventListener('hashchange', onHashChange);
    return () => window.removeEventListener('hashchange', onHashChange);
  }, []);

  useEffect(() => {
    void refresh();
  }, [refresh]);

  if (!state) {
    return (
      <Centered>
        {lastSyncError ? <ErrorBanner message={lastSyncError} onRetry={() => void refresh()} /> : <Spinner />}
      </Centered>
    );
  }

  return (
    <div className="mx-auto flex min-h-screen w-full max-w-5xl flex-col md:flex-row">
      <nav aria-label="Sekcje panelu" className="shrink-0 space-y-4 border-b border-surface-border p-4 md:w-56 md:border-b-0 md:border-r">
        <h1 className="text-lg font-bold">FocusPoints</h1>
        <PointsBalance profile={state.profile} />
        <ul className="flex flex-wrap gap-1 md:flex-col">
          {SECTIONS.map((item) => (
            <li key={item.id}>
              <a
                href={`#${item.id}`}
                aria-current={item.id === section ? 'page' : undefined}
                className={`block rounded-md px-3 py-1.5 text-sm focus-visible:outline focus-visible:outline-2 focus-visible:outline-accent ${
                  item.id === section ? 'bg-accent-strong text-white' : 'text-slate-300 hover:bg-surface-border/50'
                }`}
              >
                <span aria-hidden="true">{item.icon} </span>
                {item.label}
              </a>
            </li>
          ))}
        </ul>
      </nav>
      <main className="min-w-0 flex-1 space-y-4 p-4">
        {lastSyncError && isStale && <ErrorBanner message={lastSyncError} onRetry={() => void refresh()} />}
        {section === 'tasks' && <TasksPage state={state} />}
        {section === 'shop' && <ShopPage state={state} clockOffsetMs={clockOffsetMs} />}
        {section === 'targets' && <TargetsPage state={state} />}
        {section === 'settings' && <SettingsPage state={state} onLogout={() => void logout()} />}
        {section === 'history' && <HistoryPage />}
      </main>
    </div>
  );
}

export default function App() {
  const session = useSession();

  return (
    <ToastProvider>
      {session === undefined ? (
        <Centered>
          <Spinner />
        </Centered>
      ) : isSessionValid(session) ? (
        <Workspace />
      ) : (
        <Centered>
          <Card className="space-y-3">
            <h1 className="text-lg font-bold">FocusPoints</h1>
            <LoginForm />
          </Card>
        </Centered>
      )}
    </ToastProvider>
  );
}
