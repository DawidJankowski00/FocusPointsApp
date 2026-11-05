using FocusPoints.Api.Configuration;
using FocusPoints.Api.Data;
using FocusPoints.Shared.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace FocusPoints.Tests.Data;

public sealed class InMemoryUserDataRepositoryTests : UserDataRepositoryContractTests, IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "fp-tests-" + Guid.NewGuid().ToString("N"));
    private readonly InMemoryUserDataRepository _repository;

    public InMemoryUserDataRepositoryTests() => _repository = Create(null);

    protected override IUserDataRepository Repository => _repository;

    private string FilePath => Path.Combine(_directory, "sub", "data.json");

    private static InMemoryUserDataRepository Create(string? filePath, DateTime? now = null) => new(
        Options.Create(new StorageOptions { InMemoryFilePath = filePath }),
        new FakeTimeProvider(now ?? Now),
        NullLogger<InMemoryUserDataRepository>.Instance);

    public void Dispose()
    {
        _repository.Dispose();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public async Task File_SurvivesBetweenInstances_WithEtag()
    {
        var userId = NewUserId();
        using (var first = Create(FilePath))
        {
            await first.SaveChangesAsync(userId, new ChangeSet
            {
                Profile = NewProfile(userId, 7),
                UpsertTasks = [NewTask(userId)],
                NewLedgerEntries = [NewEntry(userId, Now)],
            }, CancellationToken.None);
        }

        using var second = Create(FilePath);
        var loaded = await second.LoadAggregateAsync(userId, CancellationToken.None);

        Assert.Equal(7, loaded!.Profile.CurrentPoints);
        Assert.False(string.IsNullOrEmpty(loaded.Profile.ETag));
        Assert.Single(loaded.Tasks);
        Assert.Single(await second.GetHistoryAsync(userId, Now.AddDays(-1), CancellationToken.None));

        loaded.Profile.CurrentPoints = 8;
        await second.SaveChangesAsync(userId, new ChangeSet { Profile = loaded.Profile }, CancellationToken.None);
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public async Task CorruptFile_GivesCleanStart()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        await File.WriteAllTextAsync(FilePath, "{ to nie jest json");

        using var repository = Create(FilePath);

        Assert.Null(await repository.LoadAggregateAsync(NewUserId(), CancellationToken.None));
    }

    [Fact]
    public async Task Save_PurgesExpiredLedgerAndUnlocks()
    {
        var userId = NewUserId();
        var oldEntry = NewEntry(userId, Now.AddDays(-31));
        var oldUnlock = NewUnlock(userId);
        oldUnlock.ExpiresAtUtc = Now.AddDays(-8);
        var freshUnlock = NewUnlock(userId);

        using var repository = Create(null);
        await repository.SaveChangesAsync(userId, new ChangeSet
        {
            Profile = NewProfile(userId),
            NewLedgerEntries = [oldEntry],
            UpsertUnlocks = [oldUnlock, freshUnlock],
        }, CancellationToken.None);

        Assert.Empty(await repository.GetHistoryAsync(userId, DateTime.MinValue, CancellationToken.None));
        var loaded = await repository.LoadAggregateAsync(userId, CancellationToken.None);
        Assert.Equal(freshUnlock.Id, Assert.Single(loaded!.UnlockSessions).Id);
    }

    [Fact]
    public void ChangeSet_From_DeduplicatesAndSkipsDeleted()
    {
        var aggregate = new Shared.Domain.UserAggregate { Profile = NewProfile("u") };
        var kept = NewTask("u");
        var removed = NewTask("u");
        var first = new Shared.Domain.DomainResult();
        first.MarkChanged(kept);
        first.MarkChanged(removed);
        var second = new Shared.Domain.DomainResult();
        second.MarkChanged(kept);
        second.DeletedTaskIds.Add(removed.Id);

        var changes = ChangeSet.From(aggregate, first, second);

        Assert.Same(aggregate.Profile, changes.Profile);
        Assert.Equal([kept], changes.UpsertTasks);
        Assert.Equal([removed.Id], changes.DeleteTaskIds);
    }

    [Fact]
    public void ChangeSet_From_NoChanges_IsEmpty()
    {
        var aggregate = new Shared.Domain.UserAggregate { Profile = new UserProfile() };
        Assert.True(ChangeSet.From(aggregate, new Shared.Domain.DomainResult()).IsEmpty);
    }
}
