using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Services;

namespace FocusPoints.Tests;

public class TaskCompletionTests
{
    private static readonly DateTime Now = new(2026, 11, 4, 18, 0, 0, DateTimeKind.Utc);

    private static UserAggregate Aggregate(params TaskItem[] tasks) => new()
    {
        Profile = new UserProfile { UserId = "u1", TimeZoneId = "Europe/Warsaw" },
        Tasks = [.. tasks],
    };

    private static TaskItem Single(int points = 20, bool recurring = false) =>
        new() { Id = "t1", UserId = "u1", Title = "Trening", PointsReward = points, IsRecurringDaily = recurring };

    private static TaskItem Project(bool recurring = false) => new()
    {
        Id = "p1",
        UserId = "u1",
        Title = "Projekt",
        IsProject = true,
        IsRecurringDaily = recurring,
        PointsReward = 30,
        CompletionBonusPoints = 8,
        Subtasks =
        [
            new SubTaskItem { Id = "s1", Title = "A", PointsReward = 10 },
            new SubTaskItem { Id = "s2", Title = "B", PointsReward = 10 },
            new SubTaskItem { Id = "s3", Title = "C", PointsReward = 10 },
        ],
    };

    private static void AssertError(string code, Action action) =>
        Assert.Equal(code, Assert.Throws<FocusDomainException>(action).ErrorCode);

    [Fact]
    public void CompleteTask_OneOff_AwardsPointsAndRecordsLedger()
    {
        var aggregate = Aggregate(Single());

        var result = PointsLedgerService.CompleteTask(aggregate, "t1", Now);

        Assert.Equal(20, aggregate.Profile.CurrentPoints);
        Assert.True(aggregate.Tasks[0].IsCompleted);
        Assert.Equal(Now, aggregate.Tasks[0].CompletedAtUtc);
        Assert.False(aggregate.Tasks[0].IsCompletedToday);
        Assert.Equal(20, result.PointsDelta);
        Assert.True(result.ProfileChanged);
        Assert.Contains(aggregate.Tasks[0], result.ChangedTasks);

        var entry = Assert.Single(result.NewLedgerEntries);
        Assert.Equal(LedgerEntryType.TaskCompleted, entry.Type);
        Assert.Equal(20, entry.BalanceAfter);
        Assert.Equal("Ukończono: Trening", entry.Description);
        Assert.Equal(new DateOnly(2026, 11, 4), entry.LocalDate);
    }

    [Fact]
    public void CompleteTask_Recurring_UsesTodayFlags_AndCannotRepeat()
    {
        var aggregate = Aggregate(Single(recurring: true));

        PointsLedgerService.CompleteTask(aggregate, "t1", Now);

        Assert.True(aggregate.Tasks[0].IsCompletedToday);
        Assert.Equal(Now, aggregate.Tasks[0].LastCompletedAtUtc);
        Assert.False(aggregate.Tasks[0].IsCompleted);
        AssertError(ErrorCodes.TaskAlreadyCompleted, () => PointsLedgerService.CompleteTask(aggregate, "t1", Now));
        Assert.Equal(20, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void CompleteTask_WhileInDebt_ReducesDebt()
    {
        var aggregate = Aggregate(Single());
        aggregate.Profile.CurrentPoints = -30;

        PointsLedgerService.CompleteTask(aggregate, "t1", Now);

        Assert.Equal(-10, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void CompleteTask_Unknown_Fails() =>
        AssertError(ErrorCodes.TaskNotFound, () => PointsLedgerService.CompleteTask(Aggregate(), "x", Now));

    [Fact]
    public void CompleteTask_OnProject_Fails() =>
        AssertError(ErrorCodes.ProjectHasSubtasks, () => PointsLedgerService.CompleteTask(Aggregate(Project()), "p1", Now));

    [Fact]
    public void CompleteSubtask_Sequence_AwardsPointsAndFinalBonus()
    {
        var aggregate = Aggregate(Project());

        PointsLedgerService.CompleteSubtask(aggregate, "p1", "s1", Now);
        Assert.Equal(10, aggregate.Profile.CurrentPoints);

        PointsLedgerService.CompleteSubtask(aggregate, "p1", "s2", Now);
        Assert.Equal(20, aggregate.Profile.CurrentPoints);
        Assert.False(aggregate.Tasks[0].IsDone);

        var last = PointsLedgerService.CompleteSubtask(aggregate, "p1", "s3", Now);

        Assert.Equal(38, aggregate.Profile.CurrentPoints);
        Assert.True(aggregate.Tasks[0].IsCompleted);
        Assert.Equal(18, last.PointsDelta);
        Assert.Equal("Projekt ukończony! +8 pkt premii", last.Message);
        Assert.Equal([LedgerEntryType.SubtaskCompleted, LedgerEntryType.ProjectBonus], last.NewLedgerEntries.Select(e => e.Type));
    }

    [Fact]
    public void CompleteSubtask_RecurringProject_UsesTodayFlag()
    {
        var aggregate = Aggregate(Project(recurring: true));
        foreach (var id in new[] { "s1", "s2", "s3" })
        {
            PointsLedgerService.CompleteSubtask(aggregate, "p1", id, Now);
        }

        Assert.True(aggregate.Tasks[0].IsCompletedToday);
        Assert.False(aggregate.Tasks[0].IsCompleted);
    }

    [Fact]
    public void CompleteSubtask_Errors()
    {
        var aggregate = Aggregate(Project());
        AssertError(ErrorCodes.TaskNotFound, () => PointsLedgerService.CompleteSubtask(aggregate, "x", "s1", Now));
        AssertError(ErrorCodes.SubtaskNotFound, () => PointsLedgerService.CompleteSubtask(aggregate, "p1", "x", Now));

        PointsLedgerService.CompleteSubtask(aggregate, "p1", "s1", Now);
        AssertError(ErrorCodes.SubtaskAlreadyCompleted, () => PointsLedgerService.CompleteSubtask(aggregate, "p1", "s1", Now));

        aggregate.Tasks[0].IsCompleted = true;
        AssertError(ErrorCodes.TaskAlreadyCompleted, () => PointsLedgerService.CompleteSubtask(aggregate, "p1", "s2", Now));
    }
}
