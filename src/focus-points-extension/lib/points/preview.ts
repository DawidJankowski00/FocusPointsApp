import {
  COMPLETION_BONUS_RATIO,
  DEFAULT_PENALTY_RATIO,
  PENALTY_POINTS_MAX,
  PENALTY_POINTS_MIN,
  POINTS_PER_MINUTE,
  TIME_BASED_POINTS_MIN,
  WORK_TO_REWARD_RATIO,
} from '@/lib/constants';

// Lustro PointsCalculator wyłącznie do podglądu w UI: punkty i tak liczy serwer.

export function timeBasedPoints(minutes: number): number {
  return Math.max(TIME_BASED_POINTS_MIN, Math.round(minutes * WORK_TO_REWARD_RATIO));
}

export function completionBonus(subtasksSum: number): number {
  if (subtasksSum <= 0) {
    return 0;
  }

  const bonus = Math.ceil(subtasksSum * COMPLETION_BONUS_RATIO);
  return bonus % 2 === 0 ? bonus : bonus + 1;
}

export function defaultPenalty(reward: number): number {
  const penalty = Math.ceil(reward * DEFAULT_PENALTY_RATIO);
  return Math.min(PENALTY_POINTS_MAX, Math.max(PENALTY_POINTS_MIN, penalty));
}

export function unlockCost(minutes: number): number {
  return minutes * POINTS_PER_MINUTE;
}
