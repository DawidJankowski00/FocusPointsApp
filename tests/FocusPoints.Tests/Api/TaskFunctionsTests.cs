using FocusPoints.Api.Functions;
using FocusPoints.Api.Services.Ai;
using FocusPoints.Shared;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;

namespace FocusPoints.Tests.Api;

public sealed class TaskFunctionsTests : IDisposable
{
    private readonly FunctionTestHost _host = new();
    private readonly TaskFunctions _tasks;
    private readonly StateFunctions _state;

    public TaskFunctionsTests()
    {
        _tasks = new TaskFunctions(_host.Users, _host.Workspace, new HeuristicLocalTaskEstimator());
        _state = new StateFunctions(_host.Users, _host.Workspace, _host.Repository, _host.Clock);
    }

    public void Dispose() => _host.Dispose();

    private async Task<ActionResponse> Create(string body) =>
        FunctionTestHost.Read<ActionResponse>(await _tasks.Create(FunctionTestHost.Request(body), CancellationToken.None), 201);

    private async Task<ActionResponse> CreateManual(int points = 20, string title = "Zadanie") =>
        await Create($$"""{"title":"{{title}}","allocationMode":"Manual","pointsReward":{{points}}}""");

    private async Task<ActionResponse> Complete(string id) =>
        FunctionTestHost.Read<ActionResponse>(await _tasks.Complete(FunctionTestHost.Request(), id, CancellationToken.None));

    private static async Task<string> ErrorOf(Func<Task> action) =>
        (await Assert.ThrowsAsync<FocusDomainException>(action)).ErrorCode;

    [Fact]
    public async Task ManualTask_Complete_AddsPoints_AndSecondCompleteConflicts()
    {
        var created = await CreateManual();
        var id = Assert.Single(created.State.Tasks).Id;

        var completed = await Complete(id);

        Assert.Equal(20, completed.PointsDelta);
        Assert.Equal(20, completed.State.Profile.CurrentPoints);
        Assert.True(Assert.Single(completed.State.Tasks).IsCompleted);
        Assert.Equal(ErrorCodes.TaskAlreadyCompleted, await ErrorOf(() => Complete(id)));
    }

    [Fact]
    public async Task TimeBasedTask_CalculatesPoints()
    {
        var created = await Create("""{"title":"Nauka","allocationMode":"TimeBased","estimatedMinutes":30}""");
        Assert.Equal(20, Assert.Single(created.State.Tasks).PointsReward);
    }

    [Fact]
    public async Task AiTask_UsesServerEstimate_NotClientPoints()
    {
        var created = await Create("""{"title":"Przygotować raport kwartalny","allocationMode":"AiEstimated","pointsReward":200}""");

        var task = Assert.Single(created.State.Tasks);
        Assert.NotEqual(200, task.PointsReward);
        Assert.Equal(0, task.PointsReward % 2);
        Assert.NotNull(task.AiJustification);
        Assert.NotNull(task.DifficultyLevel);
    }

    [Fact]
    public async Task Project_CompletingAllSubtasks_AddsBonus()
    {
        var created = await Create("""{"title":"Projekt","allocationMode":"Manual","subtasks":[{"title":"A","pointsReward":10},{"title":"B","estimatedMinutes":30}]}""");
        var project = Assert.Single(created.State.Tasks);
        Assert.Equal(30, project.PointsReward);
        Assert.Equal(8, project.CompletionBonusPoints);

        Assert.Equal(ErrorCodes.ProjectHasSubtasks, await ErrorOf(() => Complete(project.Id)));

        var first = FunctionTestHost.Read<ActionResponse>(await _tasks.CompleteSubtask(FunctionTestHost.Request(), project.Id, project.Subtasks[0].Id, CancellationToken.None));
        Assert.Equal(10, first.PointsDelta);

        var last = FunctionTestHost.Read<ActionResponse>(await _tasks.CompleteSubtask(FunctionTestHost.Request(), project.Id, project.Subtasks[1].Id, CancellationToken.None));
        Assert.Equal(28, last.PointsDelta);
        Assert.Equal(38, last.State.Profile.CurrentPoints);
        Assert.True(Assert.Single(last.State.Tasks).IsCompleted);
        Assert.Contains("premii", last.Message, StringComparison.Ordinal);

        Assert.Equal(ErrorCodes.SubtaskAlreadyCompleted, await ErrorOf(() => _tasks.CompleteSubtask(FunctionTestHost.Request(), project.Id, project.Subtasks[0].Id, CancellationToken.None)));
        Assert.Equal(ErrorCodes.SubtaskNotFound, await ErrorOf(() => _tasks.CompleteSubtask(FunctionTestHost.Request(), project.Id, "brak", CancellationToken.None)));
    }

    [Fact]
    public async Task Patch_ChangesFields_ButNotPoints()
    {
        var id = Assert.Single((await CreateManual(30)).State.Tasks).Id;

        var updated = FunctionTestHost.Read<ActionResponse>(await _tasks.Update(
            FunctionTestHost.Request("""{"title":"Nowy","isPenaltyEnabled":true,"pointsReward":200}"""),
            id,
            CancellationToken.None));

        var task = Assert.Single(updated.State.Tasks);
        Assert.Equal("Nowy", task.Title);
        Assert.Equal(30, task.PointsReward);
        Assert.Equal(15, task.PenaltyPoints);
    }

    [Fact]
    public async Task Delete_RemovesTask_WithoutRefund()
    {
        var id = Assert.Single((await CreateManual()).State.Tasks).Id;
        await Complete(id);

        var deleted = FunctionTestHost.Read<ActionResponse>(await _tasks.Delete(FunctionTestHost.Request(), id, CancellationToken.None));

        Assert.Empty(deleted.State.Tasks);
        Assert.Equal(20, deleted.State.Profile.CurrentPoints);
        Assert.Equal(0, deleted.PointsDelta);
    }

    [Fact]
    public async Task UnknownTask_Fails_ForEveryOperation()
    {
        Assert.Equal(ErrorCodes.TaskNotFound, await ErrorOf(() => Complete("brak")));
        Assert.Equal(ErrorCodes.TaskNotFound, await ErrorOf(() => _tasks.Delete(FunctionTestHost.Request(), "brak", CancellationToken.None)));
        Assert.Equal(ErrorCodes.TaskNotFound, await ErrorOf(() => _tasks.Update(FunctionTestHost.Request("{}"), "brak", CancellationToken.None)));
        Assert.Equal(ErrorCodes.TaskNotFound, await ErrorOf(() => _tasks.CompleteSubtask(FunctionTestHost.Request(), "brak", "s", CancellationToken.None)));
    }

    [Fact]
    public async Task ActiveTaskLimit_IsEnforced_AndCompletedOneOffsDoNotCount()
    {
        string firstId = string.Empty;
        for (var i = 0; i < FocusConstants.MaxActiveTasks; i++)
        {
            var response = await CreateManual(1, $"Z{i}");
            firstId = response.State.Tasks[0].Id;
        }

        Assert.Equal(ErrorCodes.LimitExceeded, await ErrorOf(() => CreateManual(1, "Za dużo")));

        await Complete(firstId);
        var afterCompletion = await CreateManual(1, "Już można");
        Assert.Equal(FocusConstants.MaxActiveTasks + 1, afterCompletion.State.Tasks.Count);
    }

    [Fact]
    public async Task HistoryLists_AllOperations()
    {
        var id = Assert.Single((await CreateManual()).State.Tasks).Id;
        await Complete(id);

        var history = FunctionTestHost.Read<HistoryResponse>(await _state.GetHistory(FunctionTestHost.Request(), CancellationToken.None));

        var entry = Assert.Single(history.Entries);
        Assert.Equal(LedgerEntryType.TaskCompleted, entry.Type);
        Assert.Equal(id, entry.RelatedId);
    }
}
