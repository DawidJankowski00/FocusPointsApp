import { describe, expect, it } from 'vitest';
import type { TaskEstimationResult } from '@/lib/api/types';
import {
  bonusPreview,
  INITIAL_VALUES,
  penaltyPreview,
  rewardPreview,
  subtasksFromEstimate,
  toRequest,
  validate,
  type CreateTaskValues,
  type DraftSubtask,
} from '@/lib/tasks/createTaskForm';

const values = (overrides: Partial<CreateTaskValues> = {}): CreateTaskValues => ({
  ...INITIAL_VALUES,
  title: 'Zadanie',
  ...overrides,
});

const subtask = (overrides: Partial<DraftSubtask> = {}): DraftSubtask => ({
  key: 'k',
  title: 'Krok',
  unit: 'points',
  value: 10,
  ...overrides,
});

const estimate: TaskEstimationResult = {
  suggestedPoints: 36,
  estimatedMinutes: 53,
  difficulty: 'Medium',
  justification: 'Raport',
  suggestedSubtasks: [
    { title: 'Przygotowanie', estimatedMinutes: 10, pointsReward: 7 },
    { title: 'Realizacja', estimatedMinutes: 33, pointsReward: 22 },
    { title: 'Weryfikacja', estimatedMinutes: 10, pointsReward: 7 },
  ],
  provider: 'HeuristicLocal',
};

describe('toRequest', () => {
  it('builds a manual task', () => {
    expect(toRequest(values({ points: 20, description: '  ' }))).toEqual({
      title: 'Zadanie',
      description: null,
      allocationMode: 'Manual',
      pointsReward: 20,
      estimatedMinutes: null,
      isRecurringDaily: false,
      dueDateLocal: null,
      isPenaltyEnabled: false,
      penaltyPoints: null,
      subtasks: null,
    });
  });

  it('builds a time based task without client points', () => {
    const request = toRequest(values({ mode: 'TimeBased', minutes: 30, points: 200 }));
    expect(request).toMatchObject({ allocationMode: 'TimeBased', estimatedMinutes: 30, pointsReward: null });
  });

  it('builds an AI task without client points or minutes', () => {
    const request = toRequest(values({ mode: 'AiEstimated', estimate, points: 200 }));
    expect(request).toMatchObject({ allocationMode: 'AiEstimated', estimatedMinutes: null, pointsReward: null, subtasks: null });
  });

  it('sends AI subtasks as minutes so the server calculates points', () => {
    let next = 0;
    const subtasks = subtasksFromEstimate(estimate, () => `k${next++}`);

    const request = toRequest(values({ mode: 'AiEstimated', estimate, subtasks }));

    expect(request.subtasks).toEqual([
      { title: 'Przygotowanie', pointsReward: null, estimatedMinutes: 10 },
      { title: 'Realizacja', pointsReward: null, estimatedMinutes: 33 },
      { title: 'Weryfikacja', pointsReward: null, estimatedMinutes: 10 },
    ]);
    expect(request.pointsReward).toBeNull();
  });

  it('drops the due date for a daily task', () => {
    expect(toRequest(values({ isRecurringDaily: true, dueDateLocal: '2026-11-09' })).dueDateLocal).toBeNull();
    expect(toRequest(values({ dueDateLocal: '2026-11-09' })).dueDateLocal).toBe('2026-11-09');
  });

  it('sends the penalty only when enabled', () => {
    expect(toRequest(values({ penaltyPoints: 7 })).penaltyPoints).toBeNull();
    expect(toRequest(values({ penaltyEnabled: true, penaltyPoints: 7 }))).toMatchObject({ isPenaltyEnabled: true, penaltyPoints: 7 });
    expect(toRequest(values({ penaltyEnabled: true })).penaltyPoints).toBeNull();
  });
});

describe('validate', () => {
  it('accepts a correct form', () => expect(validate(values())).toEqual({}));

  it('requires a title', () => {
    expect(validate(values({ title: '   ' })).title).toBeDefined();
    expect(validate(values({ title: 'x'.repeat(121) })).title).toBeDefined();
  });

  it.each([
    [0, true],
    [1, false],
    [200, false],
    [201, true],
    [null, true],
  ])('manual points %s -> error %s', (points, hasError) => {
    expect(validate(values({ points })).points !== undefined).toBe(hasError);
  });

  it.each([
    [4, true],
    [5, false],
    [480, false],
    [481, true],
  ])('minutes %i -> error %s', (minutes, hasError) => {
    expect(validate(values({ mode: 'TimeBased', minutes })).minutes !== undefined).toBe(hasError);
  });

  it('requires an estimate in AI mode', () => {
    expect(validate(values({ mode: 'AiEstimated' })).estimate).toBeDefined();
    expect(validate(values({ mode: 'AiEstimated', estimate })).estimate).toBeUndefined();
  });

  it('checks subtask limits', () => {
    const errorFor = (draft: Partial<DraftSubtask>) => validate(values({ subtasks: [subtask(draft)] })).subtasks;
    expect(errorFor({})).toBeUndefined();
    expect(errorFor({ title: ' ' })).toBeDefined();
    expect(errorFor({ value: 0 })).toBeDefined();
    expect(errorFor({ value: 121 })).toBeDefined();
    expect(errorFor({ unit: 'minutes', value: 4 })).toBeDefined();
    expect(errorFor({ unit: 'minutes', value: 182 })).toBeUndefined();
    expect(errorFor({ unit: 'minutes', value: 183 })).toBeDefined();
    expect(validate(values({ subtasks: Array.from({ length: 21 }, () => subtask()) })).subtasks).toBeDefined();
  });

  it('ignores the main points field for a project', () => {
    expect(validate(values({ points: null, subtasks: [subtask()] }))).toEqual({});
  });

  it('checks an explicit penalty only', () => {
    expect(validate(values({ penaltyEnabled: true })).penaltyPoints).toBeUndefined();
    expect(validate(values({ penaltyEnabled: true, penaltyPoints: 0 })).penaltyPoints).toBeDefined();
    expect(validate(values({ penaltyEnabled: true, penaltyPoints: 201 })).penaltyPoints).toBeDefined();
  });
});

describe('previews', () => {
  it('rewardPreview follows the mode', () => {
    expect(rewardPreview(values({ points: 20 }))).toBe(20);
    expect(rewardPreview(values({ mode: 'TimeBased', minutes: 30 }))).toBe(20);
    expect(rewardPreview(values({ mode: 'AiEstimated', estimate }))).toBe(36);
    expect(rewardPreview(values({ mode: 'AiEstimated' }))).toBe(0);
  });

  it('sums subtasks and adds the project bonus', () => {
    const project = values({ subtasks: [subtask({ value: 10 }), subtask({ unit: 'minutes', value: 30 })] });
    expect(rewardPreview(project)).toBe(30);
    expect(bonusPreview(project)).toBe(8);
    expect(bonusPreview(values())).toBe(0);
  });

  it('default penalty is half of the reward', () => {
    expect(penaltyPreview(values({ points: 30 }))).toBe(15);
    expect(penaltyPreview(values({ points: 30, penaltyPoints: 7 }))).toBe(7);
  });
});
