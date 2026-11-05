// Typy 1:1 z docs/API-CONTRACT.md. Daty są stringami; konwersja tylko w warstwie prezentacji.

export type RolloverMode = 'DailyReset' | 'WeekendHalfBank';
export type PointsAllocationMode = 'Manual' | 'TimeBased' | 'AiEstimated';
export type TaskDifficulty = 'Trivial' | 'Easy' | 'Medium' | 'Hard' | 'Epic';
export type LedgerEntryType =
  | 'TaskCompleted'
  | 'SubtaskCompleted'
  | 'ProjectBonus'
  | 'UnlockPurchased'
  | 'DailyPointsExpired'
  | 'WeekendBankDeposit'
  | 'WeekendBankRelease'
  | 'Penalty';

export interface UserProfile {
  id: string;
  userId: string;
  docType: 'profile';
  email: string | null;
  displayName: string | null;
  timeZoneId: string;
  rolloverMode: RolloverMode;
  currentPoints: number;
  weekendBankPoints: number;
  allowNegativeBalance: boolean;
  blockAllApps: boolean;
  allowedAndroidPackages: string[];
  lastDailyResetDate: string | null;
  createdAtUtc: string;
}

export interface SubTaskItem {
  id: string;
  title: string;
  pointsReward: number;
  estimatedMinutes: number | null;
  isCompleted: boolean;
  completedAtUtc: string | null;
}

export interface TaskItem {
  id: string;
  userId: string;
  docType: 'task';
  title: string;
  description: string | null;
  isProject: boolean;
  allocationMode: PointsAllocationMode;
  difficultyLevel: TaskDifficulty | null;
  estimatedMinutes: number | null;
  aiJustification: string | null;
  pointsReward: number;
  completionBonusPoints: number;
  isRecurringDaily: boolean;
  isCompleted: boolean;
  completedAtUtc: string | null;
  isCompletedToday: boolean;
  lastCompletedAtUtc: string | null;
  isPenaltyEnabled: boolean;
  penaltyPoints: number;
  dueDateLocal: string | null;
  lastPenaltyAppliedDate: string | null;
  createdAtUtc: string;
  subtasks: SubTaskItem[];
}

export interface BlockedTarget {
  id: string;
  userId: string;
  docType: 'blockedTarget';
  name: string;
  androidPackageName: string | null;
  domains: string[];
  isEnabled: boolean;
  createdAtUtc: string;
}

export interface UnlockSession {
  id: string;
  userId: string;
  docType: 'unlockSession';
  targetId: string;
  minutesPurchased: number;
  pointsSpent: number;
  startedAtUtc: string;
  expiresAtUtc: string;
  ttl: number;
}

export interface LedgerEntry {
  id: string;
  userId: string;
  docType: 'ledgerEntry';
  type: LedgerEntryType;
  pointsDelta: number;
  balanceAfter: number;
  weekendBankAfter: number;
  description: string;
  relatedId: string | null;
  createdAtUtc: string;
  localDate: string;
  ttl: number;
}

export interface UserStateResponse {
  profile: UserProfile;
  tasks: TaskItem[];
  blockedTargets: BlockedTarget[];
  activeUnlocks: UnlockSession[];
  serverUtcNow: string;
  localDate: string;
  hasPointDebt: boolean;
}

export interface ActionResponse {
  state: UserStateResponse;
  pointsDelta: number;
  message: string;
}

export interface SuggestedSubTask {
  title: string;
  estimatedMinutes: number;
  pointsReward: number;
}

export interface TaskEstimationResult {
  suggestedPoints: number;
  estimatedMinutes: number;
  difficulty: TaskDifficulty;
  justification: string;
  suggestedSubtasks: SuggestedSubTask[] | null;
  provider: string;
}

export interface DevLoginResponse {
  token: string;
  userId: string;
  email: string;
  expiresAtUtc: string;
}

export interface HistoryResponse {
  entries: LedgerEntry[];
}

export interface HealthResponse {
  status: string;
  storage: string;
  storageStatus: string;
  authMode: string;
  aiProvider: string;
  realtimeEnabled: boolean;
  serverUtcNow: string;
  version: string;
}

export interface NegotiateResponse {
  enabled: boolean;
  url: string | null;
  accessToken: string | null;
}

export interface ApiError {
  errorCode: string;
  message: string;
  correlationId: string | null;
}

export interface CreateSubTaskRequest {
  title: string;
  pointsReward: number | null;
  estimatedMinutes: number | null;
}

export interface CreateTaskRequest {
  title: string;
  description: string | null;
  allocationMode: PointsAllocationMode;
  pointsReward: number | null;
  estimatedMinutes: number | null;
  isRecurringDaily: boolean;
  dueDateLocal: string | null;
  isPenaltyEnabled: boolean;
  penaltyPoints: number | null;
  subtasks: CreateSubTaskRequest[] | null;
}

export interface UpdateTaskRequest {
  title?: string | null;
  description?: string | null;
  dueDateLocal?: string | null;
  clearDueDate?: boolean | null;
  isPenaltyEnabled?: boolean | null;
  penaltyPoints?: number | null;
}

export interface TaskEstimationRequest {
  title: string;
  description: string | null;
  splitIntoSubtasks: boolean;
}

export interface CreateBlockedTargetRequest {
  name: string;
  androidPackageName: string | null;
  domains: string[] | null;
}

export interface UpdateBlockedTargetRequest {
  name?: string | null;
  androidPackageName?: string | null;
  domains?: string[] | null;
  isEnabled?: boolean | null;
}

export interface PurchaseUnlockRequest {
  targetId: string;
  minutes: number;
}

export interface UpdateSettingsRequest {
  rolloverMode?: RolloverMode | null;
  timeZoneId?: string | null;
  allowNegativeBalance?: boolean | null;
  blockAllApps?: boolean | null;
  allowedAndroidPackages?: string[] | null;
}
