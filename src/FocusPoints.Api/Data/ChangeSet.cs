using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;

namespace FocusPoints.Api.Data;

/// <summary>Jeden atomowy zapis. Oczekiwany ETag jest w Profile.ETag (null oznacza nowy profil).</summary>
public sealed class ChangeSet
{
    /// <summary>Limit operacji jednego TransactionalBatch w Cosmos DB.</summary>
    public const int MaxOperations = 100;

    public UserProfile? Profile { get; init; }
    public List<TaskItem> UpsertTasks { get; init; } = [];
    public List<string> DeleteTaskIds { get; init; } = [];
    public List<BlockedTarget> UpsertTargets { get; init; } = [];
    public List<string> DeleteTargetIds { get; init; } = [];
    public List<UnlockSession> UpsertUnlocks { get; init; } = [];
    public List<string> DeleteUnlockIds { get; init; } = [];
    public List<LedgerEntry> NewLedgerEntries { get; init; } = [];

    public int OperationCount =>
        (Profile is null ? 0 : 1)
        + UpsertTasks.Count
        + DeleteTaskIds.Count
        + UpsertTargets.Count
        + DeleteTargetIds.Count
        + UpsertUnlocks.Count
        + DeleteUnlockIds.Count
        + NewLedgerEntries.Count;

    public bool IsEmpty => OperationCount == 0;

    /// <summary>
    /// Zawsze zapisuje profil, jeśli cokolwiek się zmieniło: jego ETag chroni wszystkie
    /// dokumenty użytkownika przed równoległym zapisem (np. usunięcie i ukończenie zadania).
    /// </summary>
    public static ChangeSet From(UserAggregate aggregate, params DomainResult[] results)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        ArgumentNullException.ThrowIfNull(results);

        var deletedTasks = results.SelectMany(r => r.DeletedTaskIds).Distinct().ToList();
        var deletedTargets = results.SelectMany(r => r.DeletedTargetIds).Distinct().ToList();
        var deletedUnlocks = results.SelectMany(r => r.DeletedUnlockIds).Distinct().ToList();

        var hasChanges = Array.Exists(results, r => r.HasChanges);
        return new ChangeSet
        {
            Profile = hasChanges ? aggregate.Profile : null,
            UpsertTasks = results.SelectMany(r => r.ChangedTasks).Distinct().Where(t => !deletedTasks.Contains(t.Id)).ToList(),
            DeleteTaskIds = deletedTasks,
            UpsertTargets = results.SelectMany(r => r.ChangedTargets).Distinct().Where(t => !deletedTargets.Contains(t.Id)).ToList(),
            DeleteTargetIds = deletedTargets,
            UpsertUnlocks = results.SelectMany(r => r.ChangedUnlocks).Distinct().Where(u => !deletedUnlocks.Contains(u.Id)).ToList(),
            DeleteUnlockIds = deletedUnlocks,
            NewLedgerEntries = results.SelectMany(r => r.NewLedgerEntries).ToList(),
        };
    }

    public void EnsureWithinBatchLimit()
    {
        if (OperationCount > MaxOperations)
        {
            throw new FocusDomainException(ErrorCodes.LimitExceeded, "Zmiana obejmuje zbyt wiele dokumentów naraz.");
        }
    }
}
