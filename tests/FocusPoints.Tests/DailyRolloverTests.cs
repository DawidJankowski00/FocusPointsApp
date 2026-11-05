using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Services;

namespace FocusPoints.Tests;

/// <summary>Scenariusze S1–S22 z PLAN-1-BACKEND.md, krok A.7. 2026-11-02 to poniedziałek.</summary>
public class DailyRolloverTests
{
    private static readonly DateOnly Monday = new(2026, 11, 2);
    private static readonly DateOnly Wednesday = new(2026, 11, 4);
    private static readonly DateOnly Thursday = new(2026, 11, 5);
    private static readonly DateOnly Friday = new(2026, 11, 6);
    private static readonly DateOnly Saturday = new(2026, 11, 7);
    private static readonly DateOnly Sunday = new(2026, 11, 8);

    private static DateTime Noon(DateOnly date) => date.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc);

    private static UserAggregate Aggregate(
        DateOnly? lastReset,
        int points = 0,
        int bank = 0,
        RolloverMode mode = RolloverMode.DailyReset,
        bool allowNegative = true,
        params TaskItem[] tasks) => new()
        {
            Profile = new UserProfile
            {
                UserId = "u1",
                TimeZoneId = "UTC",
                LastDailyResetDate = lastReset,
                CurrentPoints = points,
                WeekendBankPoints = bank,
                RolloverMode = mode,
                AllowNegativeBalance = allowNegative,
            },
            Tasks = [.. tasks],
        };

    private static TaskItem Recurring(int penalty, bool completed = false) => new()
    {
        Id = "r1",
        Title = "Nawyk",
        IsRecurringDaily = true,
        IsCompletedToday = completed,
        IsPenaltyEnabled = true,
        PenaltyPoints = penalty,
    };

    private static TaskItem OneOff(int penalty, DateOnly? due, bool completed = false) => new()
    {
        Id = "o1",
        Title = "Raport",
        IsCompleted = completed,
        IsPenaltyEnabled = true,
        PenaltyPoints = penalty,
        DueDateLocal = due,
    };

    private static DailyRolloverSummary Run(UserAggregate aggregate, DateOnly today) =>
        PointsLedgerService.EvaluateDailyRollover(aggregate, Noon(today));

    [Fact]
    public void S01_NewProfile_OnlySetsDate()
    {
        var aggregate = Aggregate(null, points: 5, tasks: Recurring(10));

        var summary = Run(aggregate, Monday);

        Assert.Equal(Monday, aggregate.Profile.LastDailyResetDate);
        Assert.Equal(5, aggregate.Profile.CurrentPoints);
        Assert.True(summary.Result.ProfileChanged);
        Assert.Empty(summary.Result.NewLedgerEntries);
        Assert.Empty(summary.Result.ChangedTasks);
    }

    [Fact]
    public void S02_DailyReset_PositiveBalanceExpires()
    {
        var aggregate = Aggregate(Monday, points: 40);

        var summary = Run(aggregate, Monday.AddDays(1));

        Assert.Equal(0, aggregate.Profile.CurrentPoints);
        Assert.Equal(40, summary.PointsExpired);
        var entry = Assert.Single(summary.Result.NewLedgerEntries);
        Assert.Equal(LedgerEntryType.DailyPointsExpired, entry.Type);
        Assert.Equal(-40, entry.PointsDelta);
        Assert.Equal(Monday, entry.LocalDate);
    }

    [Fact]
    public void S03_DailyReset_DebtCarriesOver()
    {
        var aggregate = Aggregate(Monday, points: -30);
        Run(aggregate, Monday.AddDays(1));
        Assert.Equal(-30, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void S04_DailyReset_PenaltyAppliedAfterReset()
    {
        var aggregate = Aggregate(Monday, points: 40, tasks: Recurring(15));

        var summary = Run(aggregate, Monday.AddDays(1));

        Assert.Equal(-15, aggregate.Profile.CurrentPoints);
        Assert.Equal(15, summary.PenaltyPointsApplied);
        Assert.Equal(Monday, aggregate.Tasks[0].LastPenaltyAppliedDate);
        Assert.Contains(aggregate.Tasks[0], summary.Result.ChangedTasks);
    }

    [Fact]
    public void S05_Penalty_IsCappedAtDebtLimit()
    {
        var aggregate = Aggregate(Monday, tasks: Recurring(150));

        var summary = Run(aggregate, Monday.AddDays(1));

        Assert.Equal(-100, aggregate.Profile.CurrentPoints);
        Assert.Equal(100, summary.PenaltyPointsApplied);
    }

    [Fact]
    public void S06_NegativeBalanceDisabled_FloorIsZero()
    {
        var aggregate = Aggregate(Monday, allowNegative: false, tasks: Recurring(50));
        Run(aggregate, Monday.AddDays(1));
        Assert.Equal(0, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void NegativeBalanceDisabled_ExistingDebtIsNotErasedByPenalty()
    {
        var aggregate = Aggregate(Monday, points: -30, allowNegative: false, tasks: Recurring(50));
        Run(aggregate, Monday.AddDays(1));
        Assert.Equal(-30, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void S07_WeekendBank_WeekdayBanksHalfRoundedDown()
    {
        var aggregate = Aggregate(Thursday, points: 41, mode: RolloverMode.WeekendHalfBank);

        var summary = Run(aggregate, Friday);

        Assert.Equal(20, aggregate.Profile.WeekendBankPoints);
        Assert.Equal(0, aggregate.Profile.CurrentPoints);
        Assert.Equal(20, summary.PointsMovedToBank);
        Assert.Equal(21, summary.PointsExpired);
        Assert.Equal([LedgerEntryType.WeekendBankDeposit, LedgerEntryType.DailyPointsExpired], summary.Result.NewLedgerEntries.Select(e => e.Type));
    }

    [Fact]
    public void S08_WeekendBank_SaturdayReleasesBank()
    {
        var aggregate = Aggregate(Friday, bank: 60, mode: RolloverMode.WeekendHalfBank);

        var summary = Run(aggregate, Saturday);

        Assert.Equal(60, aggregate.Profile.CurrentPoints);
        Assert.Equal(0, aggregate.Profile.WeekendBankPoints);
        Assert.Equal(60, summary.PointsReleasedFromBank);
    }

    [Fact]
    public void WeekendBank_FridayPoints_AreBankedAndReleasedTheSameNight()
    {
        var aggregate = Aggregate(Friday, points: 41, bank: 10, mode: RolloverMode.WeekendHalfBank);
        Run(aggregate, Saturday);
        Assert.Equal(30, aggregate.Profile.CurrentPoints);
        Assert.Equal(0, aggregate.Profile.WeekendBankPoints);
    }

    [Fact]
    public void S09_WeekendBank_SaturdayPointsCarryToSunday()
    {
        var aggregate = Aggregate(Saturday, points: 30, mode: RolloverMode.WeekendHalfBank);
        Run(aggregate, Sunday);
        Assert.Equal(30, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void S10_WeekendBank_SundayEndResetsBalance()
    {
        var aggregate = Aggregate(Sunday, points: 30, mode: RolloverMode.WeekendHalfBank);
        Run(aggregate, Sunday.AddDays(1));
        Assert.Equal(0, aggregate.Profile.CurrentPoints);
        Assert.Equal(0, aggregate.Profile.WeekendBankPoints);
    }

    [Fact]
    public void S11_WeekendBank_PenaltyTakesBankFirst()
    {
        var aggregate = Aggregate(Wednesday, bank: 20, mode: RolloverMode.WeekendHalfBank, tasks: Recurring(30));

        var summary = Run(aggregate, Thursday);

        Assert.Equal(0, aggregate.Profile.WeekendBankPoints);
        Assert.Equal(-10, aggregate.Profile.CurrentPoints);
        Assert.Equal(30, summary.PenaltyPointsApplied);
    }

    [Fact]
    public void S12_ThreeDayGap_RecurringPenaltyAppliedOncePerDay()
    {
        var aggregate = Aggregate(Monday, tasks: Recurring(10));

        var summary = Run(aggregate, Monday.AddDays(3));

        Assert.Equal(-30, aggregate.Profile.CurrentPoints);
        Assert.Equal(3, summary.DaysProcessed);
        Assert.Equal(3, summary.Result.NewLedgerEntries.Count(e => e.Type == LedgerEntryType.Penalty));
    }

    [Fact]
    public void RecurringTask_CompletedOnFirstDay_IsPenalizedOnlyForLaterDays()
    {
        var aggregate = Aggregate(Monday, tasks: Recurring(10, completed: true));
        Run(aggregate, Monday.AddDays(3));
        Assert.Equal(-20, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void S13_SameDayCall_IsIdempotent()
    {
        var aggregate = Aggregate(Monday, tasks: Recurring(10));
        Run(aggregate, Monday.AddDays(1));

        var second = Run(aggregate, Monday.AddDays(1));

        Assert.False(second.Result.HasChanges);
        Assert.Equal(-10, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void S14_ClockMovedBack_ChangesNothing()
    {
        var aggregate = Aggregate(Wednesday, points: 40, tasks: Recurring(10));

        var summary = Run(aggregate, Monday);

        Assert.False(summary.Result.HasChanges);
        Assert.Equal(40, aggregate.Profile.CurrentPoints);
        Assert.Equal(Wednesday, aggregate.Profile.LastDailyResetDate);
    }

    [Fact]
    public void S15_OneOffDueInFuture_NoPenalty()
    {
        var aggregate = Aggregate(Monday, tasks: OneOff(10, Friday));
        Run(aggregate, Monday.AddDays(1));
        Assert.Equal(0, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void OneOffWithoutDueDate_NoPenalty()
    {
        var aggregate = Aggregate(Monday, tasks: OneOff(10, null));
        Run(aggregate, Monday.AddDays(1));
        Assert.Equal(0, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void S16_OneOffOverdue_PenaltyForEachDay()
    {
        var aggregate = Aggregate(Monday, tasks: OneOff(10, Monday));
        Run(aggregate, Monday.AddDays(2));
        Assert.Equal(-20, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void S17_OneOffCompleted_NoPenalty()
    {
        var aggregate = Aggregate(Monday, tasks: OneOff(10, Monday, completed: true));
        Run(aggregate, Monday.AddDays(2));
        Assert.Equal(0, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void S18_RecurringProject_SubtasksResetAtMidnight()
    {
        var project = new TaskItem
        {
            Id = "p1",
            IsProject = true,
            IsRecurringDaily = true,
            IsCompletedToday = true,
            Subtasks =
            [
                new SubTaskItem { Id = "s1", IsCompleted = true, CompletedAtUtc = Noon(Monday) },
                new SubTaskItem { Id = "s2", IsCompleted = true, CompletedAtUtc = Noon(Monday) },
            ],
        };
        var aggregate = Aggregate(Monday, tasks: project);

        var summary = Run(aggregate, Monday.AddDays(1));

        Assert.False(project.IsCompletedToday);
        Assert.All(project.Subtasks, s =>
        {
            Assert.False(s.IsCompleted);
            Assert.Null(s.CompletedAtUtc);
        });
        Assert.Contains(project, summary.Result.ChangedTasks);
    }

    [Fact]
    public void S19_DstChangeOvernight_ExactlyOneRollover()
    {
        var aggregate = Aggregate(new DateOnly(2026, 10, 24), points: 10, tasks: Recurring(5));
        aggregate.Profile.TimeZoneId = "Europe/Warsaw";

        // 2026-10-25, zmiana CEST -> CET; 12:00 UTC to już 25 października lokalnie.
        var summary = PointsLedgerService.EvaluateDailyRollover(aggregate, new DateTime(2026, 10, 25, 12, 0, 0, DateTimeKind.Utc));

        Assert.Equal(1, summary.DaysProcessed);
        Assert.Equal(-5, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void S20_FourHundredDayGap_IsLimited()
    {
        var today = new DateOnly(2026, 11, 2);
        var aggregate = Aggregate(today.AddDays(-400), points: 500, mode: RolloverMode.WeekendHalfBank, tasks: Recurring(10));

        var summary = Run(aggregate, today);

        Assert.Equal(366, summary.DaysProcessed);
        Assert.True(aggregate.Profile.CurrentPoints >= -100);
        Assert.True(summary.Result.NewLedgerEntries.Count <= 4);
        Assert.Equal(today, aggregate.Profile.LastDailyResetDate);
    }

    [Fact]
    public void S21_SevenDayGap_KeepsDailyEntries()
    {
        var aggregate = Aggregate(Monday, tasks: Recurring(10));

        var summary = Run(aggregate, Monday.AddDays(7));

        var penalties = summary.Result.NewLedgerEntries.Where(e => e.Type == LedgerEntryType.Penalty).ToList();
        Assert.Equal(7, penalties.Count);
        Assert.All(penalties, e => Assert.Equal(-10, e.PointsDelta));
        Assert.Equal(-10, penalties[0].BalanceAfter);
        Assert.Equal(-70, penalties[^1].BalanceAfter);
    }

    [Fact]
    public void S22_EightDayGap_AggregatesEntriesPerType()
    {
        var aggregate = Aggregate(Monday, points: 40, tasks: Recurring(10));

        var summary = Run(aggregate, Monday.AddDays(8));

        Assert.Equal(-80, aggregate.Profile.CurrentPoints);
        var penalty = Assert.Single(summary.Result.NewLedgerEntries, e => e.Type == LedgerEntryType.Penalty);
        Assert.Equal(-80, penalty.PointsDelta);
        Assert.Equal(-80, penalty.BalanceAfter);
        Assert.Equal(Monday.AddDays(8), penalty.LocalDate);
        Assert.Contains("8 dni", penalty.Description, StringComparison.Ordinal);
        Assert.Single(summary.Result.NewLedgerEntries, e => e.Type == LedgerEntryType.DailyPointsExpired);
    }

    [Fact]
    public void WorstCaseWeek_FitsCosmosBatchWithMaxActiveTasks()
    {
        var tasks = Enumerable.Range(0, FocusConstants_MaxActiveTasks).Select(i => new TaskItem
        {
            Id = $"r{i}",
            Title = $"N{i}",
            IsRecurringDaily = true,
            IsPenaltyEnabled = true,
            PenaltyPoints = 1,
        }).ToArray();
        var aggregate = Aggregate(Monday, points: 40, mode: RolloverMode.WeekendHalfBank, tasks: tasks);

        var summary = Run(aggregate, Monday.AddDays(7));

        const int ProfileAndMutation = 4;
        Assert.True(summary.Result.ChangedTasks.Count + summary.Result.NewLedgerEntries.Count + ProfileAndMutation <= 100);
    }

    [Fact]
    public void LongDescription_ListsOnlyFirstTitles()
    {
        var tasks = Enumerable.Range(0, 7).Select(i => new TaskItem
        {
            Id = $"r{i}",
            Title = $"N{i}",
            IsRecurringDaily = true,
            IsPenaltyEnabled = true,
            PenaltyPoints = 1,
        }).ToArray();
        var aggregate = Aggregate(Monday, tasks: tasks);

        var summary = Run(aggregate, Monday.AddDays(1));

        var penalty = Assert.Single(summary.Result.NewLedgerEntries);
        Assert.Equal("Kara za niewykonanie: N0, N1, N2, N3, N4 i 2 innych", penalty.Description);
    }

    private const int FocusConstants_MaxActiveTasks = Shared.FocusConstants.MaxActiveTasks;
}
