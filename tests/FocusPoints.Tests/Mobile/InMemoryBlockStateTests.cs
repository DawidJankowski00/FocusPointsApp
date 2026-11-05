using FocusPoints.Mobile.Core.Services;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Models;
using Microsoft.Extensions.Time.Testing;

namespace FocusPoints.Tests.Mobile;

public class InMemoryBlockStateTests
{
    private const string YouTube = "com.google.android.youtube";
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _clock = new(Now);

    private InMemoryBlockState Create() => new(_clock);

    internal static UserStateResponse State(DateTime serverNow, params UnlockSession[] unlocks) => new(
        new UserProfile(),
        [],
        [new BlockedTarget { Id = "t1", Name = "YouTube", AndroidPackageName = YouTube, IsEnabled = true }],
        [.. unlocks],
        serverNow,
        DateOnly.FromDateTime(serverNow),
        false);

    private static UnlockSession Unlock(string targetId, DateTime expires) => new() { TargetId = targetId, ExpiresAtUtc = expires };

    [Fact]
    public void WithoutState_NothingIsBlocked()
    {
        Assert.False(Create().TryMatchBlockedPackage(YouTube, out var target));
        Assert.Null(target);
    }

    [Fact]
    public void BlockedPackage_WithoutSession_Matches()
    {
        var state = Create();
        state.UpdateFromState(State(Now.UtcDateTime));

        Assert.True(state.TryMatchBlockedPackage(YouTube, out var target));
        Assert.Equal("t1", target!.Id);
        Assert.False(state.TryMatchBlockedPackage("com.inna.aplikacja", out _));
    }

    [Theory]
    [InlineData("t1")]
    [InlineData("global")]
    public void ActiveSession_Unlocks(string targetId)
    {
        var state = Create();
        state.UpdateFromState(State(Now.UtcDateTime, Unlock(targetId, Now.UtcDateTime.AddMinutes(5))));

        Assert.False(state.TryMatchBlockedPackage(YouTube, out _));
    }

    [Fact]
    public void Session_ExpiresByEstimatedServerTime()
    {
        var state = Create();
        state.UpdateFromState(State(Now.UtcDateTime, Unlock("t1", Now.UtcDateTime.AddMinutes(5))));

        _clock.Advance(TimeSpan.FromMinutes(6));

        Assert.True(state.TryMatchBlockedPackage(YouTube, out _));
    }

    [Fact]
    public void PhoneClockAheadOfServer_IsCorrectedByOffset()
    {
        var state = Create();
        var serverNow = Now.UtcDateTime.AddHours(-2);
        state.UpdateFromState(State(serverNow, Unlock("t1", serverNow.AddMinutes(5))));

        Assert.Equal(serverNow, state.EstimatedServerUtcNow);
        Assert.False(state.TryMatchBlockedPackage(YouTube, out _));
    }

    [Fact]
    public void PhoneClockMovedForward_DoesNotExtendUnlock()
    {
        var state = Create();
        state.UpdateFromState(State(Now.UtcDateTime, Unlock("t1", Now.UtcDateTime.AddMinutes(5))));

        _clock.Advance(TimeSpan.FromHours(2));

        Assert.True(state.TryMatchBlockedPackage(YouTube, out _));
    }

    [Fact]
    public void RestoreFromCache_KeepsSavedOffset_SoOldSessionStaysExpired()
    {
        var fetchedAt = Now.UtcDateTime;
        var cached = State(fetchedAt, Unlock("t1", fetchedAt.AddHours(1)));

        _clock.Advance(TimeSpan.FromHours(5));
        var state = Create();
        state.RestoreFromCache(cached, TimeSpan.Zero);

        Assert.True(state.TryMatchBlockedPackage(YouTube, out _));
        Assert.Equal(_clock.GetUtcNow().UtcDateTime, state.EstimatedServerUtcNow);
    }

    [Fact]
    public void UpdateFromNull_ClearsBlocking_AndRaisesEvent()
    {
        var state = Create();
        var raised = 0;
        state.StateChanged += (_, _) => raised++;

        state.UpdateFromState(State(Now.UtcDateTime));
        state.UpdateFromState(null);

        Assert.Equal(2, raised);
        Assert.Null(state.LatestState);
        Assert.False(state.TryMatchBlockedPackage(YouTube, out _));
    }

    [Fact]
    public void Debounce_BlocksDuplicates_ButAllowsOtherPackagesAndLaterEvents()
    {
        var state = Create();

        Assert.True(state.ShouldIntercept("a"));
        Assert.False(state.ShouldIntercept("a"));
        _clock.Advance(TimeSpan.FromMilliseconds(799));
        Assert.False(state.ShouldIntercept("a"));
        Assert.True(state.ShouldIntercept("b"));
        Assert.True(state.ShouldIntercept("a"));
        _clock.Advance(TimeSpan.FromMilliseconds(800));
        Assert.True(state.ShouldIntercept("a"));
    }
}
