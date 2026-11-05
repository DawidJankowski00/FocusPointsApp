using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Time;

namespace FocusPoints.Shared.Services;

/// <summary>Reguły salda punktów. Czyste funkcje: czas przychodzi z zewnątrz, brak I/O.</summary>
public static partial class PointsLedgerService
{
    public static DomainResult CompleteTask(UserAggregate aggregate, string taskId, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        var task = FindTask(aggregate, taskId);
        if (task.IsProject || task.Subtasks.Count > 0)
        {
            throw new FocusDomainException(ErrorCodes.ProjectHasSubtasks, "Projekt kończy się przez odhaczenie wszystkich podzadań.");
        }

        if (task.IsDone)
        {
            throw new FocusDomainException(ErrorCodes.TaskAlreadyCompleted, "To zadanie jest już ukończone.");
        }

        var result = new DomainResult();
        MarkTaskDone(task, utcNow);
        result.MarkChanged(task);

        var description = $"Ukończono: {task.Title}";
        Award(aggregate, result, LedgerEntryType.TaskCompleted, task.PointsReward, description, task.Id, utcNow);
        result.Message = description;
        return result;
    }

    public static DomainResult CompleteSubtask(UserAggregate aggregate, string taskId, string subtaskId, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        var task = FindTask(aggregate, taskId);
        var subtask = task.Subtasks.Find(s => s.Id == subtaskId)
            ?? throw new FocusDomainException(ErrorCodes.SubtaskNotFound, "Nie znaleziono podzadania.");

        if (subtask.IsCompleted)
        {
            throw new FocusDomainException(ErrorCodes.SubtaskAlreadyCompleted, "To podzadanie jest już ukończone.");
        }

        if (task.IsDone)
        {
            throw new FocusDomainException(ErrorCodes.TaskAlreadyCompleted, "Ten projekt jest już ukończony.");
        }

        var result = new DomainResult();
        subtask.IsCompleted = true;
        subtask.CompletedAtUtc = utcNow;
        result.MarkChanged(task);

        var description = $"Ukończono: {subtask.Title} ({task.Title})";
        Award(aggregate, result, LedgerEntryType.SubtaskCompleted, subtask.PointsReward, description, subtask.Id, utcNow);
        result.Message = description;

        if (task.Subtasks.TrueForAll(s => s.IsCompleted))
        {
            MarkTaskDone(task, utcNow);
            result.Message = $"Projekt ukończony! +{task.CompletionBonusPoints} pkt premii";
            Award(aggregate, result, LedgerEntryType.ProjectBonus, task.CompletionBonusPoints, $"Premia za projekt: {task.Title}", task.Id, utcNow);
        }

        return result;
    }

    private static TaskItem FindTask(UserAggregate aggregate, string taskId) =>
        aggregate.Tasks.Find(t => t.Id == taskId)
        ?? throw new FocusDomainException(ErrorCodes.TaskNotFound, "Nie znaleziono zadania.");

    private static void MarkTaskDone(TaskItem task, DateTime utcNow)
    {
        if (task.IsRecurringDaily)
        {
            task.IsCompletedToday = true;
            task.LastCompletedAtUtc = utcNow;
        }
        else
        {
            task.IsCompleted = true;
            task.CompletedAtUtc = utcNow;
        }
    }

    private static void Award(
        UserAggregate aggregate,
        DomainResult result,
        LedgerEntryType type,
        int points,
        string description,
        string relatedId,
        DateTime utcNow)
    {
        aggregate.Profile.CurrentPoints += points;
        result.ProfileChanged = true;
        result.PointsDelta += points;
        var localDate = UserClock.GetLocalDate(utcNow, aggregate.Profile.TimeZoneId);
        result.NewLedgerEntries.Add(NewEntry(aggregate.Profile, type, points, description, relatedId, utcNow, localDate));
    }

    private static LedgerEntry NewEntry(
        UserProfile profile,
        LedgerEntryType type,
        int delta,
        string description,
        string? relatedId,
        DateTime utcNow,
        DateOnly localDate) =>
        new()
        {
            Id = LedgerEntry.NewId(),
            UserId = profile.UserId,
            Type = type,
            PointsDelta = delta,
            BalanceAfter = profile.CurrentPoints,
            WeekendBankAfter = profile.WeekendBankPoints,
            Description = description,
            RelatedId = relatedId,
            CreatedAtUtc = utcNow,
            LocalDate = localDate,
        };
}
