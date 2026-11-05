import type { CreateTaskRequest, PointsAllocationMode, TaskEstimationResult } from '@/lib/api/types';
import {
  DESCRIPTION_MAX_LENGTH,
  MANUAL_POINTS_MAX,
  MANUAL_POINTS_MIN,
  MAX_SUBTASKS_PER_PROJECT,
  PENALTY_POINTS_MAX,
  PENALTY_POINTS_MIN,
  SUBTASK_MINUTES_MAX,
  SUBTASK_MINUTES_MIN,
  SUBTASK_POINTS_MAX,
  SUBTASK_POINTS_MIN,
  TIME_BASED_MINUTES_MAX,
  TIME_BASED_MINUTES_MIN,
  TITLE_MAX_LENGTH,
} from '@/lib/constants';
import { completionBonus, defaultPenalty, timeBasedPoints } from '@/lib/points/preview';

export interface DraftSubtask {
  key: string;
  title: string;
  unit: 'points' | 'minutes';
  value: number | null;
}

export interface CreateTaskValues {
  title: string;
  description: string;
  isRecurringDaily: boolean;
  dueDateLocal: string;
  mode: PointsAllocationMode;
  points: number | null;
  minutes: number;
  estimate: TaskEstimationResult | null;
  splitIntoSubtasks: boolean;
  subtasks: DraftSubtask[];
  penaltyEnabled: boolean;
  /** null oznacza karę domyślną (50% nagrody). */
  penaltyPoints: number | null;
}

export const INITIAL_VALUES: CreateTaskValues = {
  title: '',
  description: '',
  isRecurringDaily: false,
  dueDateLocal: '',
  mode: 'Manual',
  points: 10,
  minutes: 30,
  estimate: null,
  splitIntoSubtasks: false,
  subtasks: [],
  penaltyEnabled: false,
  penaltyPoints: null,
};

export type FormErrors = Partial<Record<'title' | 'description' | 'points' | 'minutes' | 'estimate' | 'subtasks' | 'penaltyPoints', string>>;

function inRange(value: number | null, min: number, max: number): boolean {
  return value !== null && Number.isInteger(value) && value >= min && value <= max;
}

export function subtaskPoints(subtask: DraftSubtask): number {
  if (subtask.value === null) {
    return 0;
  }

  return subtask.unit === 'points' ? subtask.value : timeBasedPoints(subtask.value);
}

/** Szacowana nagroda do podglądu; wartość ostateczną wylicza serwer. */
export function rewardPreview(values: CreateTaskValues): number {
  if (values.subtasks.length > 0) {
    return values.subtasks.reduce((sum, subtask) => sum + subtaskPoints(subtask), 0);
  }

  switch (values.mode) {
    case 'Manual':
      return values.points ?? 0;
    case 'TimeBased':
      return timeBasedPoints(values.minutes);
    case 'AiEstimated':
      return values.estimate?.suggestedPoints ?? 0;
  }
}

export const bonusPreview = (values: CreateTaskValues) =>
  values.subtasks.length > 0 ? completionBonus(rewardPreview(values)) : 0;

export const penaltyPreview = (values: CreateTaskValues) =>
  values.penaltyPoints ?? defaultPenalty(rewardPreview(values));

function validateSubtasks(subtasks: DraftSubtask[]): string | undefined {
  if (subtasks.length > MAX_SUBTASKS_PER_PROJECT) {
    return `Projekt może mieć najwyżej ${MAX_SUBTASKS_PER_PROJECT} podzadań.`;
  }

  for (const subtask of subtasks) {
    const title = subtask.title.trim();
    if (title.length === 0 || title.length > TITLE_MAX_LENGTH) {
      return `Każde podzadanie musi mieć tytuł (do ${TITLE_MAX_LENGTH} znaków).`;
    }

    if (subtask.unit === 'points' && !inRange(subtask.value, SUBTASK_POINTS_MIN, SUBTASK_POINTS_MAX)) {
      return `„${title}”: punkty muszą wynosić od ${SUBTASK_POINTS_MIN} do ${SUBTASK_POINTS_MAX}.`;
    }

    if (subtask.unit === 'minutes' && !inRange(subtask.value, SUBTASK_MINUTES_MIN, SUBTASK_MINUTES_MAX)) {
      return `„${title}”: czas musi wynosić od ${SUBTASK_MINUTES_MIN} do ${SUBTASK_MINUTES_MAX} minut. Dłuższą pracę podziel na kilka podzadań.`;
    }
  }

  return undefined;
}

/** Te same limity co na serwerze. Serwer sprawdza je ponownie. */
export function validate(values: CreateTaskValues): FormErrors {
  const errors: FormErrors = {};
  const title = values.title.trim();

  if (title.length === 0 || title.length > TITLE_MAX_LENGTH) {
    errors.title = `Tytuł musi mieć od 1 do ${TITLE_MAX_LENGTH} znaków.`;
  }

  if (values.description.trim().length > DESCRIPTION_MAX_LENGTH) {
    errors.description = `Opis może mieć najwyżej ${DESCRIPTION_MAX_LENGTH} znaków.`;
  }

  if (values.subtasks.length > 0) {
    errors.subtasks = validateSubtasks(values.subtasks);
  } else if (values.mode === 'Manual' && !inRange(values.points, MANUAL_POINTS_MIN, MANUAL_POINTS_MAX)) {
    errors.points = `Nagroda musi wynosić od ${MANUAL_POINTS_MIN} do ${MANUAL_POINTS_MAX} pkt.`;
  } else if (values.mode === 'TimeBased' && !inRange(values.minutes, TIME_BASED_MINUTES_MIN, TIME_BASED_MINUTES_MAX)) {
    errors.minutes = `Czas musi wynosić od ${TIME_BASED_MINUTES_MIN} do ${TIME_BASED_MINUTES_MAX} minut.`;
  } else if (values.mode === 'AiEstimated' && !values.estimate) {
    errors.estimate = 'Najpierw wyceń zadanie.';
  }

  if (values.penaltyEnabled && values.penaltyPoints !== null && !inRange(values.penaltyPoints, PENALTY_POINTS_MIN, PENALTY_POINTS_MAX)) {
    errors.penaltyPoints = `Kara musi wynosić od ${PENALTY_POINTS_MIN} do ${PENALTY_POINTS_MAX} pkt.`;
  }

  return Object.fromEntries(Object.entries(errors).filter(([, message]) => message !== undefined)) as FormErrors;
}

export function subtasksFromEstimate(estimate: TaskEstimationResult, nextKey: () => string): DraftSubtask[] {
  return (estimate.suggestedSubtasks ?? []).map((subtask) => ({
    key: nextKey(),
    title: subtask.title,
    // Podzadania z AI idą jako minuty: punkty liczy serwer.
    unit: 'minutes',
    value: subtask.estimatedMinutes,
  }));
}

export function toRequest(values: CreateTaskValues): CreateTaskRequest {
  const hasSubtasks = values.subtasks.length > 0;

  return {
    title: values.title.trim(),
    description: values.description.trim() || null,
    allocationMode: values.mode,
    pointsReward: !hasSubtasks && values.mode === 'Manual' ? values.points : null,
    estimatedMinutes: !hasSubtasks && values.mode === 'TimeBased' ? values.minutes : null,
    isRecurringDaily: values.isRecurringDaily,
    dueDateLocal: values.isRecurringDaily ? null : values.dueDateLocal || null,
    isPenaltyEnabled: values.penaltyEnabled,
    penaltyPoints: values.penaltyEnabled ? values.penaltyPoints : null,
    subtasks: hasSubtasks
      ? values.subtasks.map((subtask) => ({
          title: subtask.title.trim(),
          pointsReward: subtask.unit === 'points' ? subtask.value : null,
          estimatedMinutes: subtask.unit === 'minutes' ? subtask.value : null,
        }))
      : null,
  };
}
