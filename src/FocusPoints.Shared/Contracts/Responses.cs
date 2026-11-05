using FocusPoints.Shared.Models;

namespace FocusPoints.Shared.Contracts;

public sealed record UserStateResponse(
    UserProfile Profile,
    List<TaskItem> Tasks,
    List<BlockedTarget> BlockedTargets,
    List<UnlockSession> ActiveUnlocks,
    DateTime ServerUtcNow,
    DateOnly LocalDate,
    bool HasPointDebt);

/// <summary>Każda mutacja zwraca pełny, świeży stan użytkownika.</summary>
public sealed record ActionResponse(UserStateResponse State, int PointsDelta, string Message);

public sealed record TaskEstimationResult(
    int SuggestedPoints,
    int EstimatedMinutes,
    TaskDifficulty Difficulty,
    string Justification,
    List<SuggestedSubTask>? SuggestedSubtasks,
    string Provider);

public sealed record SuggestedSubTask(string Title, int EstimatedMinutes, int PointsReward);

public sealed record DevLoginResponse(string Token, string UserId, string Email, DateTime ExpiresAtUtc);

public sealed record HistoryResponse(List<LedgerEntry> Entries);

public sealed record HealthResponse(
    string Status,
    string Storage,
    string StorageStatus,
    string AuthMode,
    string AiProvider,
    bool RealtimeEnabled,
    DateTime ServerUtcNow,
    string Version);

public sealed record NegotiateResponse(bool Enabled, string? Url, string? AccessToken);

public sealed record ApiError(string ErrorCode, string Message, string? CorrelationId);
