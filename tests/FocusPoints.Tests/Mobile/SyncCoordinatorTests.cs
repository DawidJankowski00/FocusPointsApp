using FocusPoints.Mobile.Core.Services;
using FocusPoints.Shared.Models;
using static FocusPoints.Tests.Mobile.MobileTestHost;

namespace FocusPoints.Tests.Mobile;

public sealed class SyncCoordinatorTests : IDisposable
{
    private readonly MobileTestHost _host = new();
    private readonly SyncCoordinator _sync;

    public SyncCoordinatorTests() => _sync = new SyncCoordinator(_host.Api, _host.Cache, _host.BlockState, _host.Clock);

    public void Dispose()
    {
        _sync.Dispose();
        _host.Dispose();
    }

    [Fact]
    public async Task Startup_NetworkFailure_KeepsStateFromSqlite()
    {
        await _host.SignInAsync();
        await _host.Cache.SaveStateAsync(_host.NewState(points: 25), TimeSpan.FromSeconds(9));
        _host.Handler.Respond = _ => throw new HttpRequestException("offline");
        var changes = 0;
        _sync.ConnectivityChanged += (_, _) => changes++;

        await _sync.InitializeOnStartupAsync();

        Assert.Equal(25, _host.BlockState.LatestState!.Profile.CurrentPoints);
        Assert.Equal(TimeSpan.FromSeconds(9), _host.BlockState.ServerClockOffset);
        Assert.True(_sync.IsOffline);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task Startup_Online_RefreshesFromServer()
    {
        await _host.SignInAsync();
        await _host.Cache.SaveStateAsync(_host.NewState(points: 25), TimeSpan.Zero);
        _host.Handler.Respond = _ => Task.FromResult(StubHandler.Json(_host.NewState(points: 70)));

        await _sync.InitializeOnStartupAsync();

        Assert.Equal(70, _host.BlockState.LatestState!.Profile.CurrentPoints);
        Assert.False(_sync.IsOffline);
    }

    [Fact]
    public async Task WithoutSession_DoesNotCallServer()
    {
        await _sync.InitializeOnStartupAsync();
        Assert.Empty(_host.Handler.Requests);
    }

    [Fact]
    public async Task ReconnectingClearsOfflineFlag()
    {
        await _host.SignInAsync();
        _host.Handler.Respond = _ => throw new HttpRequestException("offline");
        await _sync.RefreshNowAsync();
        Assert.True(_sync.IsOffline);

        _host.Handler.Respond = _ => Task.FromResult(StubHandler.Json(_host.NewState()));
        await _sync.OnAppResumedAsync();

        Assert.False(_sync.IsOffline);
    }

    [Fact]
    public async Task Resume_RaisesEvent_EvenOffline()
    {
        await _host.SignInAsync();
        _host.Handler.Respond = _ => throw new HttpRequestException("offline");
        var resumed = 0;
        _sync.AppResumed += (_, _) => resumed++;

        await _sync.OnAppResumedAsync();

        Assert.Equal(1, resumed);
    }

    [Fact]
    public async Task OverlappingRefreshes_CallServerOnce()
    {
        await _host.SignInAsync();
        var release = new TaskCompletionSource<HttpResponseMessage>();
        _host.Handler.Respond = _ => release.Task;

        var first = _sync.RefreshNowAsync();
        await WaitUntil(() => _host.Handler.Requests.Count == 1);
        await _sync.RefreshNowAsync();
        release.SetResult(StubHandler.Json(_host.NewState()));
        await first;

        Assert.Single(_host.Handler.Requests);
    }

    [Fact]
    public async Task PeriodicRefresh_RunsEvery60Seconds_UntilStopped()
    {
        await _host.SignInAsync();
        _host.Handler.Respond = _ => Task.FromResult(StubHandler.Json(_host.NewState()));

        _sync.StartPeriodicRefresh();
        _host.Clock.Advance(TimeSpan.FromSeconds(60));
        await WaitUntil(() => _host.Handler.Requests.Count == 1);

        _sync.StopPeriodicRefresh();
        _host.Clock.Advance(TimeSpan.FromSeconds(120));
        await Task.Delay(50);
        Assert.Single(_host.Handler.Requests);
    }

    [Fact]
    public void UnlockExpired_FiresAtNextExpiry_AndIsRescheduledOnNewState()
    {
        var expired = 0;
        _sync.UnlockExpired += (_, _) => expired++;
        var now = _host.Clock.GetUtcNow().UtcDateTime;

        _host.BlockState.UpdateFromState(_host.NewState(unlocks: [new UnlockSession { ExpiresAtUtc = now.AddMinutes(5) }]));
        _host.Clock.Advance(TimeSpan.FromMinutes(4));
        Assert.Equal(0, expired);

        var later = _host.Clock.GetUtcNow().UtcDateTime;
        _host.BlockState.UpdateFromState(_host.NewState(unlocks: [new UnlockSession { ExpiresAtUtc = later.AddMinutes(5) }]));
        _host.Clock.Advance(TimeSpan.FromMinutes(4));
        Assert.Equal(0, expired);

        _host.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(1, expired);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }
}
