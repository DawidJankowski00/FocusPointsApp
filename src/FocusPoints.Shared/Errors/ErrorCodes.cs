namespace FocusPoints.Shared.Errors;

public static class ErrorCodes
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string InvalidJson = "INVALID_JSON";
    public const string InvalidTimezone = "INVALID_TIMEZONE";
    public const string Unauthenticated = "UNAUTHENTICATED";
    public const string TaskNotFound = "TASK_NOT_FOUND";
    public const string SubtaskNotFound = "SUBTASK_NOT_FOUND";
    public const string TargetNotFound = "TARGET_NOT_FOUND";
    public const string TaskAlreadyCompleted = "TASK_ALREADY_COMPLETED";
    public const string SubtaskAlreadyCompleted = "SUBTASK_ALREADY_COMPLETED";
    public const string ProjectHasSubtasks = "PROJECT_HAS_SUBTASKS";
    public const string InsufficientPoints = "INSUFFICIENT_POINTS";
    public const string PointDebtActive = "POINT_DEBT_ACTIVE";
    public const string TargetDisabled = "TARGET_DISABLED";
    public const string LimitExceeded = "LIMIT_EXCEEDED";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
    public const string StorageUnavailable = "STORAGE_UNAVAILABLE";
    public const string InternalError = "INTERNAL_ERROR";
}
