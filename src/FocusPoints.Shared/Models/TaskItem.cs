using System.Text.Json.Serialization;

namespace FocusPoints.Shared.Models;

public sealed class TaskItem
{
    public string Id { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string DocType { get; set; } = DocumentTypes.Task;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsProject { get; set; }
    public PointsAllocationMode AllocationMode { get; set; }
    public TaskDifficulty? DifficultyLevel { get; set; }
    public int? EstimatedMinutes { get; set; }
    public string? AiJustification { get; set; }
    public int PointsReward { get; set; }
    public int CompletionBonusPoints { get; set; }
    public bool IsRecurringDaily { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public bool IsCompletedToday { get; set; }
    public DateTime? LastCompletedAtUtc { get; set; }
    public bool IsPenaltyEnabled { get; set; }
    public int PenaltyPoints { get; set; }
    public DateOnly? DueDateLocal { get; set; }
    public DateOnly? LastPenaltyAppliedDate { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public List<SubTaskItem> Subtasks { get; set; } = [];

    [JsonIgnore]
    public bool IsDone => IsRecurringDaily ? IsCompletedToday : IsCompleted;

    public static string NewId() => $"task_{Guid.NewGuid():N}";
}
