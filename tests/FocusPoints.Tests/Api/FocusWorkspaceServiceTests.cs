using FocusPoints.Api.Auth;
using FocusPoints.Api.Configuration;
using FocusPoints.Api.Data;
using FocusPoints.Api.Realtime;
using FocusPoints.Api.Services;
using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace FocusPoints.Tests.Api;

public sealed class FocusWorkspaceServiceTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 11, 4, 12, 0, 0, TimeSpan.Zero);
    private static readonly UserContext User = new("u1", "a@b.c", "Ala");

    private readonly FakeTimeProvider _clock = new(Start);
    private readonly InMemoryUserDataRepository _repository;
    private readonly CountingNotifier _notifier = new();
    private readonly FocusWorkspaceService _service;

    public FocusWorkspaceServiceTests()
    {
        _repository = new InMemoryUserDataRepository(Options.Create(new StorageOptions()), _clock, NullLogger<InMemoryUserDataRepository>.Instance);
        _service = new FocusWorkspaceService(_repository, _notifier, _clock, NullLogger<FocusWorkspaceService>.Instance);
    }

    public void Dispose() => _repository.Dispose();

    private sealed class CountingNotifier : IRealtimeNotifier
    {
        public int Count { get; private set; }
        public bool Fail { get; set; }
        public bool IsEnabled => true;

        public FocusPoints.Shared.Contracts.NegotiateResponse Negotiate(string userId) => new(true, "url", "token");

        public Task NotifyStateChangedAsync(string userId, CancellationToken ct)
        {
            Count++;
            return Fail ? Task.FromException(new InvalidOperationException("SignalR")) : Task.CompletedTask;
        }
    }

    private static TaskItem NewTask(string id, int points, bool recurring = false, int penalty = 0) => new()
    {
        Id = id,
        UserId = User.UserId,
        Title = id,
        PointsReward = points,
        IsRecurringDaily = recurring,
        IsPenaltyEnabled = penalty > 0,
        PenaltyPoints = penalty,
    };

    private static FocusWorkspaceService.Mutation AddTask(TaskItem task) => (aggregate, _) =>
    {
        aggregate.Tasks.Add(task);
        var result = new DomainResult();
        result.MarkChanged(task);
        return result;
    };

    private async Task GivePoints(int points)
    {
        await _service.ExecuteAsync(User, AddTask(NewTask("gift", points)), CancellationToken.None);
        await _service.ExecuteAsync(User, (a, now) => PointsLedgerService.CompleteTask(a, "gift", now), CancellationToken.None);
    }

    [Fact]
    public async Task FirstRequest_CreatesDefaultProfile()
    {
        var state = await _service.GetStateAsync(User, CancellationToken.None);

        Assert.Equal("profile_u1", state.Profile.Id);
        Assert.Equal("a@b.c", state.Profile.Email);
        Assert.Equal("UTC", state.Profile.TimeZoneId);
        Assert.Equal(RolloverMode.DailyReset, state.Profile.RolloverMode);
        Assert.Equal(0, state.Profile.CurrentPoints);
        Assert.Equal(new DateOnly(2026, 11, 4), state.Profile.LastDailyResetDate);
        Assert.Equal(Start.UtcDateTime, state.ServerUtcNow);
        Assert.Equal(new DateOnly(2026, 11, 4), state.LocalDate);
        Assert.False(state.HasPointDebt);
        Assert.Null(state.Profile.ETag);
        Assert.NotNull(await _repository.LoadAggregateAsync("u1", CancellationToken.None));
    }

    [Fact]
    public async Task GetState_WithoutChanges_DoesNotWrite()
    {
        await _service.GetStateAsync(User, CancellationToken.None);
        var writes = _notifier.Count;

        await _service.GetStateAsync(User, CancellationToken.None);

        Assert.Equal(writes, _notifier.Count);
    }

    [Fact]
    public async Task CrossingMidnight_DuringGetState_SavesRollover()
    {
        await GivePoints(40);
        _clock.Advance(TimeSpan.FromDays(1));

        var state = await _service.GetStateAsync(User, CancellationToken.None);

        Assert.Equal(0, state.Profile.CurrentPoints);
        var stored = await _repository.LoadAggregateAsync("u1", CancellationToken.None);
        Assert.Equal(0, stored!.Profile.CurrentPoints);
        Assert.Equal(new DateOnly(2026, 11, 5), stored.Profile.LastDailyResetDate);
        var history = await _repository.GetHistoryAsync("u1", DateTime.MinValue, CancellationToken.None);
        Assert.Contains(history, e => e.Type == LedgerEntryType.DailyPointsExpired);
    }

    [Fact]
    public async Task DebtFlag_ReflectsNegativeBalance()
    {
        await _service.ExecuteAsync(User, AddTask(NewTask("r", 10, recurring: true, penalty: 15)), CancellationToken.None);
        _clock.Advance(TimeSpan.FromDays(1));

        var state = await _service.GetStateAsync(User, CancellationToken.None);

        Assert.Equal(-15, state.Profile.CurrentPoints);
        Assert.True(state.HasPointDebt);
    }

    [Fact]
    public async Task ParallelPurchases_WithBalanceForOne_GiveOneSuccessAndOneRefusal()
    {
        await GivePoints(10);

        var attempts = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Attempt()));

        Assert.Equal(1, attempts.Count(code => code is null));
        Assert.Equal(1, attempts.Count(code => code == ErrorCodes.InsufficientPoints));

        var stored = await _repository.LoadAggregateAsync("u1", CancellationToken.None);
        Assert.Equal(0, stored!.Profile.CurrentPoints);

        async Task<string?> Attempt()
        {
            try
            {
                await _service.ExecuteAsync(User, (a, now) => PointsLedgerService.PurchaseUnlock(a, "global", 5, now), CancellationToken.None);
                return null;
            }
            catch (FocusDomainException ex)
            {
                return ex.ErrorCode;
            }
        }
    }

    [Fact]
    public async Task DomainError_SavesNothing_NotEvenRollover()
    {
        await GivePoints(40);
        _clock.Advance(TimeSpan.FromDays(1));

        await Assert.ThrowsAsync<FocusDomainException>(() =>
            _service.ExecuteAsync(User, (a, now) => PointsLedgerService.CompleteTask(a, "brak", now), CancellationToken.None));

        var stored = await _repository.LoadAggregateAsync("u1", CancellationToken.None);
        Assert.Equal(40, stored!.Profile.CurrentPoints);
        Assert.Equal(new DateOnly(2026, 11, 4), stored.Profile.LastDailyResetDate);
    }

    [Fact]
    public async Task PersistentConflict_FailsAfterThreeAttempts()
    {
        await _service.GetStateAsync(User, CancellationToken.None);
        var calls = 0;
        var repository = new AlwaysConflictingRepository(_repository, () => calls++);
        var service = new FocusWorkspaceService(repository, _notifier, _clock, NullLogger<FocusWorkspaceService>.Instance);

        var (status, error) = FocusPoints.Api.Http.ErrorMapper.Map(
            await Assert.ThrowsAsync<ConcurrencyConflictException>(() => service.ExecuteAsync(User, AddTask(NewTask("x", 1)), CancellationToken.None)),
            null);

        Assert.Equal(3, calls);
        Assert.Equal(409, status);
        Assert.Equal(ErrorCodes.ConcurrencyConflict, error.ErrorCode);
    }

    private sealed class AlwaysConflictingRepository(IUserDataRepository inner, Action onSave) : IUserDataRepository
    {
        public Task<UserAggregate?> LoadAggregateAsync(string userId, CancellationToken ct) => inner.LoadAggregateAsync(userId, ct);

        public Task SaveChangesAsync(string userId, ChangeSet changes, CancellationToken ct)
        {
            onSave();
            throw new ConcurrencyConflictException();
        }

        public Task<IReadOnlyList<LedgerEntry>> GetHistoryAsync(string userId, DateTime sinceUtc, CancellationToken ct) => inner.GetHistoryAsync(userId, sinceUtc, ct);

        public Task<StorageHealth> CheckHealthAsync(CancellationToken ct) => inner.CheckHealthAsync(ct);
    }

    [Fact]
    public async Task NotifierFailure_DoesNotBreakOperation()
    {
        _notifier.Fail = true;
        var response = await _service.ExecuteAsync(User, AddTask(NewTask("x", 1)), CancellationToken.None);
        Assert.Single(response.State.Tasks);
    }

    [Fact]
    public async Task State_SortsOpenTasksFirst_AndHidesExpiredUnlocks()
    {
        await GivePoints(10);
        await _service.ExecuteAsync(User, AddTask(NewTask("open", 1)), CancellationToken.None);
        await _service.ExecuteAsync(User, (a, now) => PointsLedgerService.PurchaseUnlock(a, "global", 1, now), CancellationToken.None);

        var active = await _service.GetStateAsync(User, CancellationToken.None);
        Assert.Equal(["open", "gift"], active.Tasks.Select(t => t.Id));
        Assert.Single(active.ActiveUnlocks);

        _clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Empty((await _service.GetStateAsync(User, CancellationToken.None)).ActiveUnlocks);
    }
}
