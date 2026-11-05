using FocusPoints.Api.Data;
using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;

namespace FocusPoints.Tests.Data;

/// <summary>Wspólny kontrakt repozytorium; uruchamiany dla każdej implementacji.</summary>
public abstract class UserDataRepositoryContractTests
{
    protected static readonly DateTime Now = new(2026, 11, 4, 18, 0, 0, DateTimeKind.Utc);

    protected abstract IUserDataRepository Repository { get; }

    protected static string NewUserId() => $"test_{Guid.NewGuid():N}";

    protected static UserProfile NewProfile(string userId, int points = 0) => new()
    {
        Id = UserProfile.IdFor(userId),
        UserId = userId,
        CurrentPoints = points,
        CreatedAtUtc = Now,
    };

    protected static TaskItem NewTask(string userId, string title = "Zadanie") => new()
    {
        Id = TaskItem.NewId(),
        UserId = userId,
        Title = title,
        PointsReward = 10,
        CreatedAtUtc = Now,
        Subtasks = [new SubTaskItem { Id = SubTaskItem.NewId(), Title = "Krok", PointsReward = 5 }],
    };

    protected static BlockedTarget NewTarget(string userId) => new()
    {
        Id = BlockedTarget.NewId(),
        UserId = userId,
        Name = "YouTube",
        Domains = ["youtube.com"],
        CreatedAtUtc = Now,
    };

    protected static UnlockSession NewUnlock(string userId) => new()
    {
        Id = UnlockSession.NewId(),
        UserId = userId,
        TargetId = "global",
        StartedAtUtc = Now,
        ExpiresAtUtc = Now.AddMinutes(5),
        Ttl = 3600,
    };

    protected static LedgerEntry NewEntry(string userId, DateTime createdAt) => new()
    {
        Id = LedgerEntry.NewId(),
        UserId = userId,
        Type = LedgerEntryType.TaskCompleted,
        PointsDelta = 10,
        BalanceAfter = 10,
        Description = "Wpis",
        CreatedAtUtc = createdAt,
        LocalDate = DateOnly.FromDateTime(createdAt),
    };

    private async Task<UserAggregate> Load(string userId) =>
        (await Repository.LoadAggregateAsync(userId, CancellationToken.None))!;

    [ContractFact]
    public async Task UnknownUser_LoadsNull()
    {
        Assert.Null(await Repository.LoadAggregateAsync(NewUserId(), CancellationToken.None));
    }

    [ContractFact]
    public async Task SavedAggregate_IsReadBackWithAllDocuments()
    {
        var userId = NewUserId();
        var task = NewTask(userId);
        var target = NewTarget(userId);
        var unlock = NewUnlock(userId);

        await Repository.SaveChangesAsync(userId, new ChangeSet
        {
            Profile = NewProfile(userId, 40),
            UpsertTasks = [task],
            UpsertTargets = [target],
            UpsertUnlocks = [unlock],
        }, CancellationToken.None);

        var loaded = await Load(userId);

        Assert.Equal(40, loaded.Profile.CurrentPoints);
        Assert.False(string.IsNullOrEmpty(loaded.Profile.ETag));
        Assert.Equal(task.Id, Assert.Single(loaded.Tasks).Id);
        Assert.Equal("Krok", Assert.Single(loaded.Tasks[0].Subtasks).Title);
        Assert.Equal(target.Id, Assert.Single(loaded.BlockedTargets).Id);
        Assert.Equal(unlock.Id, Assert.Single(loaded.UnlockSessions).Id);
    }

    [ContractFact]
    public async Task Users_AreIsolated()
    {
        var first = NewUserId();
        var second = NewUserId();
        await Repository.SaveChangesAsync(first, new ChangeSet { Profile = NewProfile(first), UpsertTasks = [NewTask(first)] }, CancellationToken.None);
        await Repository.SaveChangesAsync(second, new ChangeSet { Profile = NewProfile(second) }, CancellationToken.None);

        Assert.Empty((await Load(second)).Tasks);
        Assert.Single((await Load(first)).Tasks);
    }

    [ContractFact]
    public async Task EtagConflict_Throws_AndChangesNothing()
    {
        var userId = NewUserId();
        await Repository.SaveChangesAsync(userId, new ChangeSet { Profile = NewProfile(userId, 1) }, CancellationToken.None);

        var stale = await Load(userId);
        var fresh = await Load(userId);
        fresh.Profile.CurrentPoints = 2;
        await Repository.SaveChangesAsync(userId, new ChangeSet { Profile = fresh.Profile }, CancellationToken.None);

        stale.Profile.CurrentPoints = 3;
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
            Repository.SaveChangesAsync(userId, new ChangeSet { Profile = stale.Profile, UpsertTasks = [NewTask(userId)] }, CancellationToken.None));

        var loaded = await Load(userId);
        Assert.Equal(2, loaded.Profile.CurrentPoints);
        Assert.Empty(loaded.Tasks);
    }

    [ContractFact]
    public async Task CreatingExistingProfile_IsAConflict()
    {
        var userId = NewUserId();
        await Repository.SaveChangesAsync(userId, new ChangeSet { Profile = NewProfile(userId) }, CancellationToken.None);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
            Repository.SaveChangesAsync(userId, new ChangeSet { Profile = NewProfile(userId) }, CancellationToken.None));
    }

    [ContractFact]
    public async Task TooManyOperations_AreRejected_AndChangeNothing()
    {
        var userId = NewUserId();
        await Repository.SaveChangesAsync(userId, new ChangeSet { Profile = NewProfile(userId) }, CancellationToken.None);

        var tasks = Enumerable.Range(0, ChangeSet.MaxOperations + 1).Select(_ => NewTask(userId)).ToList();
        var ex = await Assert.ThrowsAsync<FocusDomainException>(() =>
            Repository.SaveChangesAsync(userId, new ChangeSet { UpsertTasks = tasks }, CancellationToken.None));

        Assert.Equal(ErrorCodes.LimitExceeded, ex.ErrorCode);
        Assert.Empty((await Load(userId)).Tasks);
    }

    [ContractFact]
    public async Task Upsert_ReplacesDocument_AndDelete_RemovesIt()
    {
        var userId = NewUserId();
        var task = NewTask(userId);
        var target = NewTarget(userId);
        var unlock = NewUnlock(userId);
        await Repository.SaveChangesAsync(userId, new ChangeSet { Profile = NewProfile(userId), UpsertTasks = [task], UpsertTargets = [target], UpsertUnlocks = [unlock] }, CancellationToken.None);

        var loaded = await Load(userId);
        loaded.Tasks[0].Title = "Nowy";
        await Repository.SaveChangesAsync(userId, new ChangeSet { Profile = loaded.Profile, UpsertTasks = [loaded.Tasks[0]] }, CancellationToken.None);
        Assert.Equal("Nowy", Assert.Single((await Load(userId)).Tasks).Title);

        loaded = await Load(userId);
        await Repository.SaveChangesAsync(userId, new ChangeSet
        {
            Profile = loaded.Profile,
            DeleteTaskIds = [task.Id],
            DeleteTargetIds = [target.Id],
            DeleteUnlockIds = [unlock.Id],
        }, CancellationToken.None);

        loaded = await Load(userId);
        Assert.Empty(loaded.Tasks);
        Assert.Empty(loaded.BlockedTargets);
        Assert.Empty(loaded.UnlockSessions);
    }

    [ContractFact]
    public async Task History_IsFilteredByDate_NewestFirst_AndNotPartOfAggregate()
    {
        var userId = NewUserId();
        var old = NewEntry(userId, Now.AddDays(-10));
        var recent = NewEntry(userId, Now.AddDays(-1));
        var newest = NewEntry(userId, Now);
        await Repository.SaveChangesAsync(userId, new ChangeSet { Profile = NewProfile(userId), NewLedgerEntries = [old, recent, newest] }, CancellationToken.None);

        var history = await Repository.GetHistoryAsync(userId, Now.AddDays(-7), CancellationToken.None);

        Assert.Equal([newest.Id, recent.Id], history.Select(e => e.Id));
    }

    [ContractFact]
    public async Task LoadedAggregate_IsAWorkingCopy()
    {
        var userId = NewUserId();
        await Repository.SaveChangesAsync(userId, new ChangeSet { Profile = NewProfile(userId, 5) }, CancellationToken.None);

        var loaded = await Load(userId);
        loaded.Profile.CurrentPoints = 999;

        Assert.Equal(5, (await Load(userId)).Profile.CurrentPoints);
    }

    [ContractFact]
    public async Task Health_IsOk()
    {
        var health = await Repository.CheckHealthAsync(CancellationToken.None);
        Assert.Equal(StorageHealth.Ok, health.Status);
    }
}
