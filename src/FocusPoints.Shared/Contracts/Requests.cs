using FocusPoints.Shared.Models;

namespace FocusPoints.Shared.Contracts;

public sealed record DevLoginRequest(string Email, string? DisplayName);

public sealed record CreateTaskRequest(
    string Title,
    string? Description,
    PointsAllocationMode AllocationMode,
    int? PointsReward,
    int? EstimatedMinutes,
    bool IsRecurringDaily,
    DateOnly? DueDateLocal,
    bool IsPenaltyEnabled,
    int? PenaltyPoints,
    List<CreateSubTaskRequest>? Subtasks);

/// <summary>Dokładnie jedno z pól: PointsReward albo EstimatedMinutes.</summary>
public sealed record CreateSubTaskRequest(string Title, int? PointsReward, int? EstimatedMinutes);

/// <summary>Punktów nie można zmieniać po utworzeniu zadania.</summary>
public sealed record UpdateTaskRequest(
    string? Title,
    string? Description,
    DateOnly? DueDateLocal,
    bool? ClearDueDate,
    bool? IsPenaltyEnabled,
    int? PenaltyPoints);

public sealed record TaskEstimationRequest(string Title, string? Description, bool SplitIntoSubtasks);

public sealed record CreateBlockedTargetRequest(string Name, string? AndroidPackageName, List<string>? Domains);

public sealed record UpdateBlockedTargetRequest(
    string? Name,
    string? AndroidPackageName,
    List<string>? Domains,
    bool? IsEnabled);

public sealed record PurchaseUnlockRequest(string TargetId, int Minutes);

public sealed record UpdateSettingsRequest(
    RolloverMode? RolloverMode,
    string? TimeZoneId,
    bool? AllowNegativeBalance,
    bool? BlockAllApps = null,
    List<string>? AllowedAndroidPackages = null);
