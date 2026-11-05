import { request } from './client';
import type {
  ActionResponse,
  CreateBlockedTargetRequest,
  CreateTaskRequest,
  DevLoginResponse,
  HealthResponse,
  HistoryResponse,
  NegotiateResponse,
  PurchaseUnlockRequest,
  TaskEstimationRequest,
  TaskEstimationResult,
  UpdateBlockedTargetRequest,
  UpdateSettingsRequest,
  UpdateTaskRequest,
  UserStateResponse,
} from './types';

const id = encodeURIComponent;

export const getHealth = () => request<HealthResponse>('GET', '/health', undefined, { authenticated: false });
export const devLogin = (email: string, displayName: string | null = null) =>
  request<DevLoginResponse>('POST', '/dev/login', { email, displayName }, { authenticated: false });

export const getState = () => request<UserStateResponse>('GET', '/state');
export const getHistory = (days = 7) => request<HistoryResponse>('GET', `/history?days=${days}`);
export const updateSettings = (body: UpdateSettingsRequest) => request<ActionResponse>('PUT', '/settings', body);

export const createTask = (body: CreateTaskRequest) => request<ActionResponse>('POST', '/tasks', body);
export const updateTask = (taskId: string, body: UpdateTaskRequest) =>
  request<ActionResponse>('PATCH', `/tasks/${id(taskId)}`, body);
export const deleteTask = (taskId: string) => request<ActionResponse>('DELETE', `/tasks/${id(taskId)}`);
export const completeTask = (taskId: string) => request<ActionResponse>('POST', `/tasks/${id(taskId)}/complete`);
export const completeSubtask = (taskId: string, subtaskId: string) =>
  request<ActionResponse>('POST', `/tasks/${id(taskId)}/subtasks/${id(subtaskId)}/complete`);
export const estimateTask = (body: TaskEstimationRequest) =>
  request<TaskEstimationResult>('POST', '/tasks/estimate', body);

export const createTarget = (body: CreateBlockedTargetRequest) => request<ActionResponse>('POST', '/targets', body);
export const updateTarget = (targetId: string, body: UpdateBlockedTargetRequest) =>
  request<ActionResponse>('PATCH', `/targets/${id(targetId)}`, body);
export const deleteTarget = (targetId: string) => request<ActionResponse>('DELETE', `/targets/${id(targetId)}`);

export const purchaseUnlock = (body: PurchaseUnlockRequest) =>
  request<ActionResponse>('POST', '/unlocks/purchase', body);

export const negotiate = () => request<NegotiateResponse>('POST', '/negotiate');
