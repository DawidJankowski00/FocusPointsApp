namespace FocusPoints.Shared.Models;

public enum RolloverMode
{
    DailyReset,
    WeekendHalfBank,
}

public enum PointsAllocationMode
{
    Manual,
    TimeBased,
    AiEstimated,
}

public enum TaskDifficulty
{
    Trivial,
    Easy,
    Medium,
    Hard,
    Epic,
}

public enum LedgerEntryType
{
    TaskCompleted,
    SubtaskCompleted,
    ProjectBonus,
    UnlockPurchased,
    DailyPointsExpired,
    WeekendBankDeposit,
    WeekendBankRelease,
    Penalty,
}

public static class DocumentTypes
{
    public const string Profile = "profile";
    public const string Task = "task";
    public const string BlockedTarget = "blockedTarget";
    public const string UnlockSession = "unlockSession";
    public const string LedgerEntry = "ledgerEntry";
}
