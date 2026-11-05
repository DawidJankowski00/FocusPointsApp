namespace FocusPoints.Shared;

/// <summary>Reguły biznesowe FocusPoints. Zmiana wartości wymaga aktualizacji PRD.</summary>
public static class FocusConstants
{
    public const int PointsPerMinute = 2;
    public const double WorkToRewardRatio = 0.66;
    public const int MinPointsBalance = -100;

    public const int ManualPointsMin = 1;
    public const int ManualPointsMax = 200;
    public const int TimeBasedMinutesMin = 5;
    public const int TimeBasedMinutesMax = 480;
    public const int TimeBasedPointsMin = 2;
    public const int AiPointsMin = 2;
    public const int AiPointsMax = 120;

    public const int SubtaskPointsMin = 1;
    public const int SubtaskPointsMax = 120;
    public const int SubtaskMinutesMin = 5;
    public const int SubtaskMinutesMax = 182;
    public const int MaxSubtasksPerProject = 20;
    public const int MaxActiveTasks = 60;
    public const int AiSubtasksMin = 3;
    public const int AiSubtasksMax = 6;

    public const double CompletionBonusRatio = 0.25;
    public const double DefaultPenaltyRatio = 0.5;
    public const int PenaltyPointsMin = 1;
    public const int PenaltyPointsMax = 200;
    public const double WeekendBankRatio = 0.5;

    public const int UnlockMinutesMin = 1;
    public const int UnlockMinutesMax = 120;
    public const string GlobalTargetId = "global";
    public const int MaxBlockedTargets = 50;
    public const int MaxDomainsPerTarget = 20;
    public const int TargetNameMaxLength = 60;
    public const int MaxAllowedPackages = 300;

    public const int MaxRolloverDaysProcessed = 366;
    public const int MaxDetailedRolloverDays = 7;
    public const int TitleMaxLength = 120;
    public const int DescriptionMaxLength = 1000;

    public const string CosmosDatabaseName = "FocusPointsDb";
    public const string CosmosContainerName = "UsersData";
    public const string CosmosPartitionKeyPath = "/userId";

    public static readonly TimeSpan UnlockSessionTtlAfterExpiry = TimeSpan.FromDays(7);
    public static readonly TimeSpan LedgerEntryTtl = TimeSpan.FromDays(30);

    public static IReadOnlyList<int> ShopPackagesMinutes { get; } = [5, 15, 30];
}
