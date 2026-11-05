namespace FocusPoints.Shared.Domain;

/// <summary>Podsumowanie rozliczenia dnia wraz ze zmianami do zapisania.</summary>
public sealed record DailyRolloverSummary(
    DomainResult Result,
    int DaysProcessed,
    int PointsExpired,
    int PointsMovedToBank,
    int PointsReleasedFromBank,
    int PenaltyPointsApplied);
