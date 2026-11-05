using FocusPoints.Api.Functions;
using FocusPoints.Api.Services.Ai;
using FocusPoints.Shared;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;

namespace FocusPoints.Tests.Api;

public sealed class TargetFunctionsTests : IDisposable
{
    private readonly FunctionTestHost _host = new();
    private readonly TargetFunctions _targets;
    private readonly TaskFunctions _tasks;

    public TargetFunctionsTests()
    {
        _targets = new TargetFunctions(_host.Users, _host.Workspace);
        _tasks = new TaskFunctions(_host.Users, _host.Workspace, new HeuristicLocalTaskEstimator());
    }

    public void Dispose() => _host.Dispose();

    private async Task<string> CreateYouTube()
    {
        var response = FunctionTestHost.Read<ActionResponse>(await _targets.Create(
            FunctionTestHost.Request("""{"name":"YouTube","androidPackageName":"com.google.android.youtube","domains":["https://www.YouTube.com/watch?v=1","youtu.be"]}"""),
            CancellationToken.None), 201);
        return response.State.BlockedTargets[^1].Id;
    }

    private async Task GivePoints(int points)
    {
        var created = FunctionTestHost.Read<ActionResponse>(await _tasks.Create(
            FunctionTestHost.Request($$"""{"title":"Punkty","allocationMode":"Manual","pointsReward":{{points}}}"""),
            CancellationToken.None), 201);
        await _tasks.Complete(FunctionTestHost.Request(), created.State.Tasks[0].Id, CancellationToken.None);
    }

    private async Task<ActionResponse> Purchase(string targetId, int minutes) =>
        FunctionTestHost.Read<ActionResponse>(await _targets.Purchase(
            FunctionTestHost.Request($$"""{"targetId":"{{targetId}}","minutes":{{minutes}}}"""),
            CancellationToken.None));

    private static async Task<string> ErrorOf(Func<Task> action) =>
        (await Assert.ThrowsAsync<FocusDomainException>(action)).ErrorCode;

    [Fact]
    public async Task Create_NormalizesDomains()
    {
        await CreateYouTube();
        var state = FunctionTestHost.Read<ActionResponse>(await _targets.Update(FunctionTestHost.Request("{}"), await CreateYouTube(), CancellationToken.None)).State;
        Assert.Equal(["youtube.com", "youtu.be"], state.BlockedTargets[0].Domains);
    }

    [Fact]
    public async Task Purchase_UsesServerClock_AndExtendsSameSession()
    {
        await GivePoints(20);
        var id = await CreateYouTube();
        var now = _host.Clock.GetUtcNow().UtcDateTime;

        var first = await Purchase(id, 5);
        Assert.Equal(10, first.State.Profile.CurrentPoints);
        Assert.Equal(-10, first.PointsDelta);
        var session = Assert.Single(first.State.ActiveUnlocks);
        Assert.Equal(now.AddMinutes(5), session.ExpiresAtUtc);

        var second = await Purchase(id, 5);
        var extended = Assert.Single(second.State.ActiveUnlocks);
        Assert.Equal(session.Id, extended.Id);
        Assert.Equal(now.AddMinutes(10), extended.ExpiresAtUtc);
        Assert.Equal(0, second.State.Profile.CurrentPoints);
    }

    [Fact]
    public async Task Purchase_ClientCannotSendExpiry()
    {
        await GivePoints(10);
        var now = _host.Clock.GetUtcNow().UtcDateTime;

        var response = FunctionTestHost.Read<ActionResponse>(await _targets.Purchase(
            FunctionTestHost.Request("""{"targetId":"global","minutes":5,"expiresAtUtc":"2099-01-01T00:00:00Z","currentPoints":9999}"""),
            CancellationToken.None));

        Assert.Equal(now.AddMinutes(5), Assert.Single(response.State.ActiveUnlocks).ExpiresAtUtc);
        Assert.Equal(0, response.State.Profile.CurrentPoints);
    }

    [Fact]
    public async Task Purchase_Errors()
    {
        Assert.Equal(ErrorCodes.TargetNotFound, await ErrorOf(() => Purchase("brak", 5)));
        Assert.Equal(ErrorCodes.InsufficientPoints, await ErrorOf(() => Purchase(FocusConstants.GlobalTargetId, 5)));
        Assert.Equal(ErrorCodes.ValidationFailed, await ErrorOf(() => Purchase(FocusConstants.GlobalTargetId, 0)));

        var id = await CreateYouTube();
        await _targets.Update(FunctionTestHost.Request("""{"isEnabled":false}"""), id, CancellationToken.None);
        Assert.Equal(ErrorCodes.TargetDisabled, await ErrorOf(() => Purchase(id, 5)));
    }

    [Fact]
    public async Task Delete_RemovesTargetAndItsSessions_ButNotGlobal()
    {
        await GivePoints(20);
        var id = await CreateYouTube();
        await Purchase(id, 5);
        await Purchase(FocusConstants.GlobalTargetId, 5);

        var deleted = FunctionTestHost.Read<ActionResponse>(await _targets.Delete(FunctionTestHost.Request(), id, CancellationToken.None));

        Assert.Empty(deleted.State.BlockedTargets);
        Assert.Equal(FocusConstants.GlobalTargetId, Assert.Single(deleted.State.ActiveUnlocks).TargetId);
        var stored = await _host.Repository.LoadAggregateAsync("dev_test", CancellationToken.None);
        Assert.Single(stored!.UnlockSessions);
    }

    [Fact]
    public async Task Unknown_Target_Fails()
    {
        Assert.Equal(ErrorCodes.TargetNotFound, await ErrorOf(() => _targets.Delete(FunctionTestHost.Request(), "brak", CancellationToken.None)));
        Assert.Equal(ErrorCodes.TargetNotFound, await ErrorOf(() => _targets.Update(FunctionTestHost.Request("{}"), "brak", CancellationToken.None)));
    }

    [Fact]
    public async Task TargetLimit_IsEnforced()
    {
        for (var i = 0; i < FocusConstants.MaxBlockedTargets; i++)
        {
            await CreateYouTube();
        }

        Assert.Equal(ErrorCodes.LimitExceeded, await ErrorOf(CreateYouTube));
    }

    [Fact]
    public async Task Users_DoNotSeeEachOthersTargets()
    {
        await CreateYouTube();
        var other = FunctionTestHost.Read<ActionResponse>(await _targets.Create(
            FunctionTestHost.Request("""{"name":"X","domains":["x.com"]}""", user: "dev_other"),
            CancellationToken.None), 201);

        Assert.Equal("X", Assert.Single(other.State.BlockedTargets).Name);
    }
}
