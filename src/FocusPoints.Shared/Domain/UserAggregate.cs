using FocusPoints.Shared.Models;

namespace FocusPoints.Shared.Domain;

/// <summary>Kopia robocza wszystkich dokumentów użytkownika (bez historii).</summary>
public sealed class UserAggregate
{
    public required UserProfile Profile { get; set; }
    public List<TaskItem> Tasks { get; init; } = [];
    public List<BlockedTarget> BlockedTargets { get; init; } = [];
    public List<UnlockSession> UnlockSessions { get; init; } = [];
}
