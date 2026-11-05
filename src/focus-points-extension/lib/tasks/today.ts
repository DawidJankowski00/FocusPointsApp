import type { TaskItem } from '@/lib/api/types';

export function isTaskDone(task: TaskItem): boolean {
  return task.isRecurringDaily ? task.isCompletedToday : task.isCompleted;
}

export function isOverdue(task: TaskItem, localDate: string): boolean {
  return !isTaskDone(task) && task.dueDateLocal !== null && task.dueDateLocal < localDate;
}

/** „Na dziś”: nieukończone zadania cykliczne oraz jednorazowe z terminem najpóźniej dziś; najpierw te po terminie. */
export function tasksForToday(tasks: TaskItem[], localDate: string): TaskItem[] {
  return tasks
    .filter((task) => !isTaskDone(task))
    .filter((task) => task.isRecurringDaily || (task.dueDateLocal !== null && task.dueDateLocal <= localDate))
    .sort((a, b) => (a.dueDateLocal ?? '9999').localeCompare(b.dueDateLocal ?? '9999'));
}

/** Zadania do zdobycia punktów na stronie blokady: najpierw na dziś, potem pozostałe otwarte. */
export function nearestOpenTasks(tasks: TaskItem[], localDate: string, limit: number): TaskItem[] {
  const today = tasksForToday(tasks, localDate);
  const others = tasks.filter((task) => !isTaskDone(task) && !today.includes(task));
  return [...today, ...others].slice(0, limit);
}
