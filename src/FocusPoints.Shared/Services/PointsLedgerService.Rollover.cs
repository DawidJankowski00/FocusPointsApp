using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Time;

namespace FocusPoints.Shared.Services;

public static partial class PointsLedgerService
{
    private const int MaxTitlesInPenaltyDescription = 5;

    /// <summary>
    /// Leniwe rozliczenie dnia. Kolejność jest celowa: wyliczenie kar → rollover → potrącenie kar,
    /// żeby kara nie mogła przepaść razem z resetem dodatnich punktów.
    /// </summary>
    public static DailyRolloverSummary EvaluateDailyRollover(UserAggregate aggregate, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        var profile = aggregate.Profile;
        var today = UserClock.GetLocalDate(utcNow, profile.TimeZoneId);
        var result = new DomainResult();

        if (profile.LastDailyResetDate is not { } lastReset)
        {
            profile.LastDailyResetDate = today;
            result.ProfileChanged = true;
            return new DailyRolloverSummary(result, 0, 0, 0, 0, 0);
        }

        if (today <= lastReset)
        {
            // Również gdy zegar cofnięto: ochrona anti-cheat.
            return new DailyRolloverSummary(result, 0, 0, 0, 0, 0);
        }

        var firstDay = today.DayNumber - lastReset.DayNumber > FocusConstants.MaxRolloverDaysProcessed
            ? today.AddDays(-FocusConstants.MaxRolloverDaysProcessed)
            : lastReset;
        var daysProcessed = today.DayNumber - firstDay.DayNumber;
        var run = new RolloverRun(aggregate, result, utcNow, today, daysProcessed);

        for (var endingDay = firstDay; endingDay < today; endingDay = endingDay.AddDays(1))
        {
            var (dayPenalties, penalizedTitles) = CollectDayPenalties(aggregate, result, endingDay);
            ApplyBalanceRollover(run, endingDay);
            ApplyPenalties(run, endingDay, dayPenalties, penalizedTitles);
            ResetRecurringTasks(aggregate, result);
        }

        profile.LastDailyResetDate = today;
        result.ProfileChanged = true;
        run.FlushAggregatedEntries();

        return new DailyRolloverSummary(result, daysProcessed, run.PointsExpired, run.PointsMovedToBank, run.PointsReleasedFromBank, run.PenaltyPointsApplied);
    }

    private static (int Total, List<string> Titles) CollectDayPenalties(UserAggregate aggregate, DomainResult result, DateOnly endingDay)
    {
        var total = 0;
        var titles = new List<string>();

        foreach (var task in aggregate.Tasks)
        {
            var isDueForPenalty = task.IsRecurringDaily || (task.DueDateLocal is { } due && due <= endingDay);
            if (!task.IsPenaltyEnabled || task.IsDone || task.LastPenaltyAppliedDate == endingDay || !isDueForPenalty)
            {
                continue;
            }

            task.LastPenaltyAppliedDate = endingDay;
            total += task.PenaltyPoints;
            titles.Add(task.Title);
            result.MarkChanged(task);
        }

        return (total, titles);
    }

    private static void ApplyBalanceRollover(RolloverRun run, DateOnly endingDay)
    {
        var profile = run.Profile;

        if (profile.RolloverMode == RolloverMode.DailyReset)
        {
            run.ExpirePositiveBalance(endingDay);
            profile.WeekendBankPoints = 0;
            return;
        }

        switch (endingDay.DayOfWeek)
        {
            case DayOfWeek.Saturday:
                // Punkty z soboty przechodzą na niedzielę bez cięcia.
                break;

            case DayOfWeek.Sunday:
                run.ExpirePositiveBalance(endingDay);
                profile.WeekendBankPoints = 0;
                break;

            default:
                run.DepositHalfToBank(endingDay);
                if (endingDay.DayOfWeek == DayOfWeek.Friday)
                {
                    run.ReleaseBank(endingDay);
                }

                break;
        }
    }

    private static void ApplyPenalties(RolloverRun run, DateOnly endingDay, int dayPenalties, List<string> titles)
    {
        if (dayPenalties <= 0)
        {
            return;
        }

        var profile = run.Profile;
        var fromBank = Math.Min(profile.WeekendBankPoints, dayPenalties);
        profile.WeekendBankPoints -= fromBank;

        var floor = profile.AllowNegativeBalance ? FocusConstants.MinPointsBalance : 0;
        var before = profile.CurrentPoints;
        // Math.Min: istniejący dług poniżej limitu (np. po wyłączeniu długu) nie może zostać skasowany przez karę.
        profile.CurrentPoints = Math.Min(before, Math.Max(before - (dayPenalties - fromBank), floor));

        var applied = fromBank + (before - profile.CurrentPoints);
        run.PenaltyPointsApplied += applied;
        run.AddEntry(LedgerEntryType.Penalty, -applied, DescribePenalty(titles), endingDay);
    }

    private static string DescribePenalty(List<string> titles)
    {
        var shown = string.Join(", ", titles.Take(MaxTitlesInPenaltyDescription));
        var hidden = titles.Count - MaxTitlesInPenaltyDescription;
        return hidden > 0
            ? $"Kara za niewykonanie: {shown} i {hidden} innych"
            : $"Kara za niewykonanie: {shown}";
    }

    private static void ResetRecurringTasks(UserAggregate aggregate, DomainResult result)
    {
        foreach (var task in aggregate.Tasks.Where(t => t.IsRecurringDaily))
        {
            if (!task.IsCompletedToday && !task.Subtasks.Exists(s => s.IsCompleted))
            {
                continue;
            }

            task.IsCompletedToday = false;
            foreach (var subtask in task.Subtasks)
            {
                subtask.IsCompleted = false;
                subtask.CompletedAtUtc = null;
            }

            result.MarkChanged(task);
        }
    }

    /// <summary>Stan jednego rozliczenia: bieżące sumy i wpisy historii (dzienne lub zbiorcze po długiej przerwie).</summary>
    private sealed class RolloverRun(UserAggregate aggregate, DomainResult result, DateTime utcNow, DateOnly today, int daysProcessed)
    {
        private readonly bool _aggregateEntries = daysProcessed > FocusConstants.MaxDetailedRolloverDays;
        private readonly Dictionary<LedgerEntryType, int> _totals = [];

        public UserProfile Profile { get; } = aggregate.Profile;
        public int PointsExpired { get; private set; }
        public int PointsMovedToBank { get; private set; }
        public int PointsReleasedFromBank { get; private set; }
        public int PenaltyPointsApplied { get; set; }

        public void ExpirePositiveBalance(DateOnly endingDay)
        {
            if (Profile.CurrentPoints <= 0)
            {
                return;
            }

            var expired = Profile.CurrentPoints;
            Profile.CurrentPoints = 0;
            PointsExpired += expired;
            AddEntry(LedgerEntryType.DailyPointsExpired, -expired, "Niewykorzystane punkty wygasły o północy", endingDay);
        }

        public void DepositHalfToBank(DateOnly endingDay)
        {
            if (Profile.CurrentPoints <= 0)
            {
                return;
            }

            var deposit = (int)Math.Floor(Profile.CurrentPoints * FocusConstants.WeekendBankRatio);
            if (deposit > 0)
            {
                Profile.CurrentPoints -= deposit;
                Profile.WeekendBankPoints += deposit;
                PointsMovedToBank += deposit;
                AddEntry(LedgerEntryType.WeekendBankDeposit, -deposit, "Połowa punktów trafiła do banku weekendowego", endingDay);
            }

            ExpirePositiveBalance(endingDay);
        }

        public void ReleaseBank(DateOnly endingDay)
        {
            if (Profile.WeekendBankPoints <= 0)
            {
                return;
            }

            var released = Profile.WeekendBankPoints;
            Profile.CurrentPoints += released;
            Profile.WeekendBankPoints = 0;
            PointsReleasedFromBank += released;
            AddEntry(LedgerEntryType.WeekendBankRelease, released, "Bank weekendowy dostępny na weekend", endingDay);
        }

        public void AddEntry(LedgerEntryType type, int delta, string description, DateOnly endingDay)
        {
            if (_aggregateEntries)
            {
                _totals[type] = _totals.GetValueOrDefault(type) + delta;
                return;
            }

            result.NewLedgerEntries.Add(NewEntry(Profile, type, delta, description, null, utcNow, endingDay));
        }

        public void FlushAggregatedEntries()
        {
            foreach (var (type, total) in _totals)
            {
                var description = $"Rozliczenie {daysProcessed} dni przerwy: {DescribeType(type)}";
                result.NewLedgerEntries.Add(NewEntry(Profile, type, total, description, null, utcNow, today));
            }
        }

        private static string DescribeType(LedgerEntryType type) => type switch
        {
            LedgerEntryType.DailyPointsExpired => "wygasłe punkty",
            LedgerEntryType.WeekendBankDeposit => "wpłaty do banku weekendowego",
            LedgerEntryType.WeekendBankRelease => "uwolnienia banku weekendowego",
            _ => "kary za niewykonane zadania",
        };
    }
}
