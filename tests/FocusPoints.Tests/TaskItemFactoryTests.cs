using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Services;

namespace FocusPoints.Tests;

public class TaskItemFactoryTests
{
    private static readonly DateTime Now = new(2026, 11, 4, 18, 0, 0, DateTimeKind.Utc);

    private static CreateTaskRequest Request(
        PointsAllocationMode mode = PointsAllocationMode.Manual,
        string title = "Zadanie",
        string? description = null,
        int? points = 10,
        int? minutes = null,
        bool recurring = false,
        DateOnly? due = null,
        bool penalty = false,
        int? penaltyPoints = null,
        List<CreateSubTaskRequest>? subtasks = null) =>
        new(title, description, mode, points, minutes, recurring, due, penalty, penaltyPoints, subtasks);

    private static TaskItem Create(CreateTaskRequest request, TaskEstimationResult? estimate = null) =>
        TaskItemFactory.Create(request, estimate, "u1", Now);

    private static void AssertFails(CreateTaskRequest request, string code = ErrorCodes.ValidationFailed)
    {
        var ex = Assert.Throws<FocusDomainException>(() => Create(request));
        Assert.Equal(code, ex.ErrorCode);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public void Manual_InRange_UsesGivenPoints(int points) =>
        Assert.Equal(points, Create(Request(points: points)).PointsReward);

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public void Manual_OutOfRange_Fails(int points) => AssertFails(Request(points: points));

    [Fact]
    public void Manual_WithoutPoints_Fails() => AssertFails(Request(points: null));

    [Theory]
    [InlineData(5, 3)]
    [InlineData(25, 17)]
    [InlineData(30, 20)]
    [InlineData(480, 317)]
    public void TimeBased_CalculatesPoints(int minutes, int expected)
    {
        var task = Create(Request(PointsAllocationMode.TimeBased, points: 200, minutes: minutes));
        Assert.Equal(expected, task.PointsReward);
        Assert.Equal(minutes, task.EstimatedMinutes);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(481)]
    public void TimeBased_OutOfRange_Fails(int minutes) =>
        AssertFails(Request(PointsAllocationMode.TimeBased, minutes: minutes));

    [Fact]
    public void TimeBased_WithoutMinutes_Fails() => AssertFails(Request(PointsAllocationMode.TimeBased));

    [Fact]
    public void AiEstimated_IgnoresClientPoints_UsesServerEstimate()
    {
        var estimate = new TaskEstimationResult(40, 60, TaskDifficulty.Medium, "Bo tak", null, "HeuristicLocal");
        var task = Create(Request(PointsAllocationMode.AiEstimated, points: 200), estimate);

        Assert.Equal(40, task.PointsReward);
        Assert.Equal(60, task.EstimatedMinutes);
        Assert.Equal(TaskDifficulty.Medium, task.DifficultyLevel);
        Assert.Equal("Bo tak", task.AiJustification);
    }

    [Fact]
    public void AiEstimated_WithoutEstimate_Fails() => AssertFails(Request(PointsAllocationMode.AiEstimated));

    [Theory]
    [InlineData("   ")]
    [InlineData("")]
    public void BlankTitle_Fails(string title) => AssertFails(Request(title: title));

    [Fact]
    public void Title_IsTrimmed_AndLimited()
    {
        Assert.Equal("Abc", Create(Request(title: "  Abc  ")).Title);
        AssertFails(Request(title: new string('x', 121)));
    }

    [Fact]
    public void Description_TooLong_Fails() => AssertFails(Request(description: new string('x', 1001)));

    [Fact]
    public void DueDate_OnRecurringTask_Fails() =>
        AssertFails(Request(recurring: true, due: new DateOnly(2026, 11, 5)));

    [Fact]
    public void Project_SumsSubtasks_AndAddsBonus()
    {
        var task = Create(Request(subtasks:
        [
            new("Punkty", 10, null),
            new("Minuty", null, 30),
        ]));

        Assert.True(task.IsProject);
        Assert.Equal(30, task.PointsReward);
        Assert.Equal(8, task.CompletionBonusPoints);
        Assert.Equal(30, task.EstimatedMinutes);
        Assert.Equal([10, 20], task.Subtasks.Select(s => s.PointsReward));
        Assert.All(task.Subtasks, s => Assert.StartsWith("sub_", s.Id, StringComparison.Ordinal));
    }

    [Fact]
    public void Project_With21Subtasks_ExceedsLimit()
    {
        var subtasks = Enumerable.Range(0, 21).Select(i => new CreateSubTaskRequest($"S{i}", 1, null)).ToList();
        AssertFails(Request(subtasks: subtasks), ErrorCodes.LimitExceeded);
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(182, 120)]
    public void Subtask_MinutesInRange_CalculatesPoints(int minutes, int expected)
    {
        var task = Create(Request(subtasks: [new("S", null, minutes)]));
        Assert.Equal(expected, Assert.Single(task.Subtasks).PointsReward);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(183)]
    public void Subtask_MinutesOutOfRange_Fails(int minutes) =>
        AssertFails(Request(subtasks: [new("S", null, minutes)]));

    [Theory]
    [InlineData(0)]
    [InlineData(121)]
    public void Subtask_PointsOutOfRange_Fails(int points) =>
        AssertFails(Request(subtasks: [new("S", points, null)]));

    [Fact]
    public void Subtask_WithBothPointsAndMinutes_Fails() =>
        AssertFails(Request(subtasks: [new("S", 10, 10)]));

    [Fact]
    public void Subtask_WithNeitherPointsNorMinutes_Fails() =>
        AssertFails(Request(subtasks: [new("S", null, null)]));

    [Fact]
    public void Penalty_DefaultsToHalfOfReward_WhenEnabled()
    {
        Assert.Equal(15, Create(Request(points: 30, penalty: true)).PenaltyPoints);
        Assert.Equal(7, Create(Request(points: 30, penalty: true, penaltyPoints: 7)).PenaltyPoints);
        Assert.Equal(0, Create(Request(points: 30)).PenaltyPoints);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public void Penalty_OutOfRange_Fails(int penalty) =>
        AssertFails(Request(penalty: true, penaltyPoints: penalty));

    [Fact]
    public void ApplyUpdate_ChangesEditableFields_NotPoints()
    {
        var task = Create(Request(points: 30, due: new DateOnly(2026, 11, 5)));

        TaskItemFactory.ApplyUpdate(task, new UpdateTaskRequest("Nowy", "Opis", null, true, true, null));

        Assert.Equal("Nowy", task.Title);
        Assert.Equal("Opis", task.Description);
        Assert.Null(task.DueDateLocal);
        Assert.Equal(15, task.PenaltyPoints);
        Assert.Equal(30, task.PointsReward);
    }

    [Fact]
    public void ApplyUpdate_DisablingPenalty_ClearsPoints()
    {
        var task = Create(Request(points: 30, penalty: true));
        TaskItemFactory.ApplyUpdate(task, new UpdateTaskRequest(null, null, null, null, false, null));
        Assert.False(task.IsPenaltyEnabled);
        Assert.Equal(0, task.PenaltyPoints);
    }

    [Fact]
    public void ApplyUpdate_DueDateOnRecurring_Fails()
    {
        var task = Create(Request(recurring: true));
        Assert.Throws<FocusDomainException>(() =>
            TaskItemFactory.ApplyUpdate(task, new UpdateTaskRequest(null, null, new DateOnly(2026, 11, 5), null, null, null)));
    }
}
