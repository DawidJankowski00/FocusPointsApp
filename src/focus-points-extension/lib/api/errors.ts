export type ApiErrorKind = 'network' | 'timeout' | 'http';

const POLISH_MESSAGES: Record<string, string> = {
  VALIDATION_FAILED: 'Sprawdź wprowadzone dane.',
  INVALID_JSON: 'Serwer nie zrozumiał żądania.',
  INVALID_TIMEZONE: 'Nieznana strefa czasowa.',
  UNAUTHENTICATED: 'Sesja wygasła. Zaloguj się ponownie.',
  TASK_NOT_FOUND: 'Nie znaleziono zadania.',
  SUBTASK_NOT_FOUND: 'Nie znaleziono podzadania.',
  TARGET_NOT_FOUND: 'Nie znaleziono blokady.',
  TASK_ALREADY_COMPLETED: 'To zadanie jest już ukończone.',
  SUBTASK_ALREADY_COMPLETED: 'To podzadanie jest już ukończone.',
  PROJECT_HAS_SUBTASKS: 'Projekt kończy się przez odhaczenie wszystkich podzadań.',
  INSUFFICIENT_POINTS: 'Za mało punktów. Wykonaj zadanie, aby zdobyć więcej.',
  POINT_DEBT_ACTIVE: 'Masz dług punktowy – najpierw odpracuj go zadaniami.',
  TARGET_DISABLED: 'Ta blokada jest wyłączona.',
  LIMIT_EXCEEDED: 'Przekroczono limit.',
  CONCURRENCY_CONFLICT: 'Dane zmieniły się w międzyczasie. Spróbuj ponownie.',
  STORAGE_UNAVAILABLE: 'Baza danych jest niedostępna. Spróbuj później.',
  INTERNAL_ERROR: 'Wystąpił błąd serwera.',
};

// Te kody niosą w treści konkretną przyczynę z serwera (np. który limit przekroczono).
const SERVER_MESSAGE_CODES = new Set(['VALIDATION_FAILED', 'LIMIT_EXCEEDED', 'INVALID_TIMEZONE']);

export function messageForError(errorCode: string, serverMessage?: string): string {
  if (serverMessage && SERVER_MESSAGE_CODES.has(errorCode)) {
    return serverMessage;
  }

  return POLISH_MESSAGES[errorCode] ?? serverMessage ?? 'Wystąpił nieoczekiwany błąd.';
}

export class ApiClientError extends Error {
  readonly kind: ApiErrorKind;
  readonly status?: number;
  readonly errorCode?: string;

  constructor(kind: ApiErrorKind, message: string, status?: number, errorCode?: string) {
    super(message);
    this.name = 'ApiClientError';
    this.kind = kind;
    this.status = status;
    this.errorCode = errorCode;
  }
}
