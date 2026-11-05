import type { UserStateResponse } from '@/lib/api/types';

export function TasksPage({ state }: { state: UserStateResponse }) {
  return <h2 className="text-lg font-semibold">Zadania ({state.tasks.length})</h2>;
}
