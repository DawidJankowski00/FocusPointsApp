using System.Net;
using System.Text.Json;
using FocusPoints.Api.Configuration;
using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Models;
using Microsoft.Azure.Cosmos;

namespace FocusPoints.Api.Data;

/// <summary>Każda operacja działa w partycji userId; zapisy idą atomowo przez TransactionalBatch.</summary>
public sealed class CosmosUserDataRepository(CosmosInitializer initializer) : IUserDataRepository
{
    public async Task<UserAggregate?> LoadAggregateAsync(string userId, CancellationToken ct)
    {
        var documents = await QueryAsync<JsonElement>(
            userId,
            new QueryDefinition("SELECT * FROM c WHERE c.docType != @ledger").WithParameter("@ledger", DocumentTypes.LedgerEntry),
            ct).ConfigureAwait(false);

        UserProfile? profile = null;
        var tasks = new List<TaskItem>();
        var targets = new List<BlockedTarget>();
        var unlocks = new List<UnlockSession>();

        foreach (var document in documents)
        {
            switch (document.GetProperty("docType").GetString())
            {
                case DocumentTypes.Profile:
                    profile = document.Deserialize<UserProfile>(ApiJson.Storage);
                    break;
                case DocumentTypes.Task:
                    tasks.Add(document.Deserialize<TaskItem>(ApiJson.Storage)!);
                    break;
                case DocumentTypes.BlockedTarget:
                    targets.Add(document.Deserialize<BlockedTarget>(ApiJson.Storage)!);
                    break;
                case DocumentTypes.UnlockSession:
                    unlocks.Add(document.Deserialize<UnlockSession>(ApiJson.Storage)!);
                    break;
            }
        }

        return profile is null
            ? null
            : new UserAggregate { Profile = profile, Tasks = tasks, BlockedTargets = targets, UnlockSessions = unlocks };
    }

    public async Task SaveChangesAsync(string userId, ChangeSet changes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(changes);

        changes.EnsureWithinBatchLimit();
        if (changes.IsEmpty)
        {
            return;
        }

        var batch = (await GetContainerAsync(ct).ConfigureAwait(false)).CreateTransactionalBatch(new PartitionKey(userId));

        if (changes.Profile is { } profile)
        {
            batch = profile.ETag is null
                ? batch.CreateItem(profile)
                : batch.ReplaceItem(profile.Id, profile, new TransactionalBatchItemRequestOptions { IfMatchEtag = profile.ETag });
        }

        changes.UpsertTasks.ForEach(task => batch = batch.UpsertItem(task));
        changes.UpsertTargets.ForEach(target => batch = batch.UpsertItem(target));
        changes.UpsertUnlocks.ForEach(unlock => batch = batch.UpsertItem(unlock));
        changes.NewLedgerEntries.ForEach(entry => batch = batch.CreateItem(entry));
        changes.DeleteTaskIds.Concat(changes.DeleteTargetIds).Concat(changes.DeleteUnlockIds).ToList()
            .ForEach(id => batch = batch.DeleteItem(id));

        try
        {
            using var response = await batch.ExecuteAsync(ct).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.Conflict)
            {
                throw new ConcurrencyConflictException();
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new StorageUnavailableException($"Zapis w Cosmos DB nie powiódł się: {response.StatusCode}.");
            }

            if (changes.Profile is not null)
            {
                changes.Profile.ETag = response[0].ETag;
            }
        }
        catch (Exception exception) when (CosmosInitializer.IsStorageFailure(exception) && !ct.IsCancellationRequested)
        {
            throw new StorageUnavailableException("Cosmos DB jest niedostępny.", exception);
        }
    }

    public async Task<IReadOnlyList<LedgerEntry>> GetHistoryAsync(string userId, DateTime sinceUtc, CancellationToken ct)
    {
        var entries = await QueryAsync<LedgerEntry>(
            userId,
            new QueryDefinition("SELECT * FROM c WHERE c.docType = @ledger").WithParameter("@ledger", DocumentTypes.LedgerEntry),
            ct).ConfigureAwait(false);

        return entries
            .Where(e => e.CreatedAtUtc >= sinceUtc)
            .OrderByDescending(e => e.CreatedAtUtc)
            .ToList();
    }

    public Task<StorageHealth> CheckHealthAsync(CancellationToken ct) =>
        Task.FromResult(new StorageHealth(StorageOptions.Cosmos, initializer.Status));

    private Task<Container> GetContainerAsync(CancellationToken ct) => initializer.GetContainerAsync(ct);

    private async Task<List<T>> QueryAsync<T>(string userId, QueryDefinition query, CancellationToken ct)
    {
        var container = await GetContainerAsync(ct).ConfigureAwait(false);
        var results = new List<T>();

        try
        {
            using var iterator = container.GetItemQueryIterator<T>(query, requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(userId) });
            while (iterator.HasMoreResults)
            {
                results.AddRange(await iterator.ReadNextAsync(ct).ConfigureAwait(false));
            }
        }
        catch (Exception exception) when (CosmosInitializer.IsStorageFailure(exception) && !ct.IsCancellationRequested)
        {
            throw new StorageUnavailableException("Cosmos DB jest niedostępny.", exception);
        }

        return results;
    }
}
