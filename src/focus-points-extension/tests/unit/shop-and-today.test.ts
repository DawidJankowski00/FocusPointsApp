import { describe, expect, it } from 'vitest';
import type { ActionResponse, TaskItem, UserStateResponse } from '@/lib/api/types';
import { formatRemaining, purchaseBlocker, purchaseOptions, unlockLabel } from '@/lib/shop';
import { isOverdue, isTaskDone, nearestOpenTasks, tasksForToday } from '@/lib/tasks/today';
import fixture from '../fixtures/action-response.json';

const base: UserStateResponse = (fixture as ActionResponse).state;

function withPoints(points: number): UserStateResponse {
  return { ...base, profile: { ...base.profile, currentPoints: points } };
}

function task(id: string, overrides: Partial<TaskItem> = {}): TaskItem {
  return { ...base.tasks[0]!, id, title: id, isProject: false, subtasks: [], dueDateLocal: null, ...overrides };
}

describe('purchaseBlocker', () => {
  it('allows a purchase within balance', () => expect(purchaseBlocker(withPoints(10), 5)).toBeNull());
  it('reports missing points', () => expect(purchaseBlocker(withPoints(9), 5)).toBe('Brakuje 1 pkt.'));
  it('reports debt first', () => expect(purchaseBlocker(withPoints(-1), 5)).toContain('dług'));
});

describe('purchaseOptions', () => {
  it('starts with global and skips disabled targets', () => {
    const enabled = base.blockedTargets[0]!;
    const options = purchaseOptions([enabled, { ...enabled, id: 'off', isEnabled: false }]);
    expect(options.map((o) => o.id)).toEqual(['global', enabled.id]);
  });
});

describe('unlockLabel', () => {
  it('names global, known and removed targets', () => {
    expect(unlockLabel('global', [])).toContain('Wszystkie');
    expect(unlockLabel('target_1', base.blockedTargets)).toBe('YouTube');
    expect(unlockLabel('brak', [])).toBe('Usunięta blokada');
  });
});

describe('formatRemaining', () => {
  it.each([
    [0, '0:00'],
    [-5000, '0:00'],
    [999, '0:01'],
    [65_000, '1:05'],
    [3_725_000, '1:02:05'],
  ])('%i ms -> %s', (ms, expected) => expect(formatRemaining(ms)).toBe(expected));
});

describe('today', () => {
  const today = '2026-11-04';

  it('lists open recurring tasks and tasks due today or earlier', () => {
    const tasks = [
      task('recurring', { isRecurringDaily: true }),
      task('recurring-done', { isRecurringDaily: true, isCompletedToday: true }),
      task('due-today', { dueDateLocal: today }),
      task('overdue', { dueDateLocal: '2026-11-01' }),
      task('future', { dueDateLocal: '2026-11-09' }),
      task('no-date'),
      task('done', { dueDateLocal: today, isCompleted: true }),
    ];

    expect(tasksForToday(tasks, today).map((t) => t.id)).toEqual(['overdue', 'due-today', 'recurring']);
  });

  it('nearestOpenTasks fills up with other open tasks', () => {
    const tasks = [task('no-date'), task('due-today', { dueDateLocal: today }), task('done', { isCompleted: true })];
    expect(nearestOpenTasks(tasks, today, 3).map((t) => t.id)).toEqual(['due-today', 'no-date']);
    expect(nearestOpenTasks(tasks, today, 1)).toHaveLength(1);
  });

  it('isOverdue ignores finished tasks and tasks without a date', () => {
    expect(isOverdue(task('a', { dueDateLocal: '2026-11-01' }), today)).toBe(true);
    expect(isOverdue(task('b', { dueDateLocal: today }), today)).toBe(false);
    expect(isOverdue(task('c'), today)).toBe(false);
    expect(isOverdue(task('d', { dueDateLocal: '2026-11-01', isCompleted: true }), today)).toBe(false);
  });

  it('isTaskDone follows the task type', () => {
    expect(isTaskDone(task('a', { isCompleted: true }))).toBe(true);
    expect(isTaskDone(task('b', { isRecurringDaily: true, isCompleted: true }))).toBe(false);
  });
});
