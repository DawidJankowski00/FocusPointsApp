using FocusPoints.Shared.Errors;

namespace FocusPoints.Shared.Services;

/// <summary>Czyste funkcje wyceny punktów. Identyczną logikę podglądu ma rozszerzenie Chrome (Plan 2, A.5).</summary>
public static class PointsCalculator
{
    public static int CalculateTimeBasedPoints(int minutes)
    {
        if (minutes is < FocusConstants.TimeBasedMinutesMin or > FocusConstants.TimeBasedMinutesMax)
        {
            throw new FocusDomainException(
                ErrorCodes.ValidationFailed,
                $"Szacowany czas musi wynosić od {FocusConstants.TimeBasedMinutesMin} do {FocusConstants.TimeBasedMinutesMax} minut.");
        }

        return RoundMinutesToPoints(minutes);
    }

    public static int NormalizeAiPoints(int raw)
    {
        var clamped = Math.Clamp(raw, FocusConstants.AiPointsMin, FocusConstants.AiPointsMax);
        return Math.Min(RoundUpToEven(clamped), FocusConstants.AiPointsMax);
    }

    public static int CalculateCompletionBonus(int subtasksSum)
    {
        if (subtasksSum <= 0)
        {
            return 0;
        }

        return RoundUpToEven((int)Math.Ceiling(subtasksSum * FocusConstants.CompletionBonusRatio));
    }

    public static int CalculateDefaultPenalty(int reward)
    {
        var penalty = (int)Math.Ceiling(reward * FocusConstants.DefaultPenaltyRatio);
        return Math.Clamp(penalty, FocusConstants.PenaltyPointsMin, FocusConstants.PenaltyPointsMax);
    }

    public static int CalculateUnlockCost(int minutes)
    {
        if (minutes is < FocusConstants.UnlockMinutesMin or > FocusConstants.UnlockMinutesMax)
        {
            throw new FocusDomainException(
                ErrorCodes.ValidationFailed,
                $"Liczba minut odblokowania musi wynosić od {FocusConstants.UnlockMinutesMin} do {FocusConstants.UnlockMinutesMax}.");
        }

        return minutes * FocusConstants.PointsPerMinute;
    }

    internal static int RoundMinutesToPoints(int minutes) =>
        Math.Max(
            FocusConstants.TimeBasedPointsMin,
            (int)Math.Round(minutes * FocusConstants.WorkToRewardRatio, MidpointRounding.AwayFromZero));

    private static int RoundUpToEven(int value) => value % 2 == 0 ? value : value + 1;
}
