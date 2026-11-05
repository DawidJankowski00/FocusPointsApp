using FocusPoints.Mobile.Core.Services;
using Microsoft.Extensions.Time.Testing;
using SQLite;

namespace FocusPoints.Tests.Mobile;

public sealed class LocalCacheDatabaseTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"fp-cache-{Guid.NewGuid():N}.db3");
    private readonly FakeTimeProvider _clock = new(Now);
    private readonly InMemoryBlockState _state;
    private readonly LocalCacheDatabase _cache;

    public LocalCacheDatabaseTests()
    {
        _state = new InMemoryBlockState(_clock);
        _cache = new LocalCacheDatabase(_path, _state);
    }

    public void Dispose()
    {
        _cache.Dispose();
        SQLiteAsyncConnection.ResetPool();
        File.Delete(_path);
    }

    [Fact]
    public async Task Session_RoundTrips()
    {
        var session = new MobileAuthSession("t", "u", "a@b.c", Now.UtcDateTime.AddDays(30), "LocalDev");

        await _cache.SaveSessionAsync(session);

        Assert.Equal(session, await _cache.GetSessionAsync());
    }

    [Fact]
    public async Task Settings_RoundTrip_AndOverwrite()
    {
        await _cache.SaveSettingsAsync(new MobileApiSettings("http://a"));
        await _cache.SaveSettingsAsync(new MobileApiSettings("http://b"));

        Assert.Equal("http://b", (await _cache.GetSettingsAsync())!.ApiBaseUrl);
    }

    [Fact]
    public async Task State_RoundTrips_WithOffset()
    {
        var state = InMemoryBlockStateTests.State(Now.UtcDateTime);

        await _cache.SaveStateAsync(state, TimeSpan.FromSeconds(42));

        var cached = await _cache.GetStateAsync();
        Assert.Equal(TimeSpan.FromSeconds(42), cached!.ServerClockOffset);
        Assert.Equal("t1", Assert.Single(cached.State.BlockedTargets).Id);
        Assert.Equal(Now.UtcDateTime, cached.State.ServerUtcNow);
    }

    [Fact]
    public async Task EnsureHydrated_LoadsRam_UsingSavedOffset_AcrossInstances()
    {
        await _cache.SaveStateAsync(InMemoryBlockStateTests.State(Now.UtcDateTime), TimeSpan.FromMinutes(3));

        _clock.Advance(TimeSpan.FromHours(5));
        var freshState = new InMemoryBlockState(_clock);
        await new LocalCacheDatabase(_path, freshState).EnsureHydratedAsync();

        Assert.NotNull(freshState.LatestState);
        Assert.Equal(TimeSpan.FromMinutes(3), freshState.ServerClockOffset);
    }

    [Fact]
    public async Task EnsureHydrated_DoesNotOverwriteFreshState()
    {
        await _cache.SaveStateAsync(InMemoryBlockStateTests.State(Now.UtcDateTime), TimeSpan.FromMinutes(3));
        _state.UpdateFromState(InMemoryBlockStateTests.State(Now.UtcDateTime));

        await _cache.EnsureHydratedAsync();

        Assert.Equal(TimeSpan.Zero, _state.ServerClockOffset);
    }

    [Fact]
    public async Task CorruptEntry_IsRemoved_WithoutThrowing()
    {
        await _cache.SaveStateAsync(InMemoryBlockStateTests.State(Now.UtcDateTime), TimeSpan.Zero);
        var raw = new SQLiteAsyncConnection(_path);
        await raw.ExecuteAsync("UPDATE CacheEntry SET JsonValue = '{ uszkodzone' WHERE Key = 'user_state'");

        await _cache.EnsureHydratedAsync();

        Assert.Null(_state.LatestState);
        Assert.Null(await _cache.GetStateAsync());
    }

    [Fact]
    public async Task ClearAccount_RemovesSessionAndState_ButKeepsSettings()
    {
        await _cache.SaveSessionAsync(new MobileAuthSession("t", "u", "a@b.c", Now.UtcDateTime, "LocalDev"));
        await _cache.SaveStateAsync(InMemoryBlockStateTests.State(Now.UtcDateTime), TimeSpan.Zero);
        await _cache.SaveSettingsAsync(new MobileApiSettings("http://a"));
        _state.UpdateFromState(InMemoryBlockStateTests.State(Now.UtcDateTime));

        await _cache.ClearAccountAsync();

        Assert.Null(await _cache.GetSessionAsync());
        Assert.Null(await _cache.GetStateAsync());
        Assert.NotNull(await _cache.GetSettingsAsync());
        Assert.Null(_state.LatestState);
    }
}
