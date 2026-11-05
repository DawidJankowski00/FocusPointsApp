using FocusPoints.Shared.Models;

namespace FocusPoints.Shared.Domain;

/// <summary>Opis zmian wykonanych na agregacie; z niego repozytorium buduje atomowy zapis.</summary>
public sealed class DomainResult
{
    public List<TaskItem> ChangedTasks { get; } = [];
    public List<string> DeletedTaskIds { get; } = [];
    public List<BlockedTarget> ChangedTargets { get; } = [];
    public List<string> DeletedTargetIds { get; } = [];
    public List<UnlockSession> ChangedUnlocks { get; } = [];
    public List<string> DeletedUnlockIds { get; } = [];
    public List<LedgerEntry> NewLedgerEntries { get; } = [];
    public bool ProfileChanged { get; set; }
    public int PointsDelta { get; set; }
    public string Message { get; set; } = string.Empty;

    public bool HasChanges =>
        ProfileChanged
        || ChangedTasks.Count > 0
        || DeletedTaskIds.Count > 0
        || ChangedTargets.Count > 0
        || DeletedTargetIds.Count > 0
        || ChangedUnlocks.Count > 0
        || DeletedUnlockIds.Count > 0
        || NewLedgerEntries.Count > 0;

    public void MarkChanged(TaskItem task)
    {
        if (!ChangedTasks.Contains(task))
        {
            ChangedTasks.Add(task);
        }
    }
}
