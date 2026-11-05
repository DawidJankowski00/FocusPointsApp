namespace FocusPoints.Shared.Models;

public sealed class SubTaskItem
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int PointsReward { get; set; }
    public int? EstimatedMinutes { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAtUtc { get; set; }

    public static string NewId() => $"sub_{Guid.NewGuid():N}";
}
