using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Validation;

namespace FocusPoints.Shared.Services;

/// <summary>Tworzy zadania z żądań klienta. Punkty zawsze wylicza serwer (Server-Authoritative).</summary>
public static class TaskItemFactory
{
    public static TaskItem Create(CreateTaskRequest request, TaskEstimationResult? serverEstimate, string userId, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.IsRecurringDaily && request.DueDateLocal is not null)
        {
            throw TaskValidator.Invalid("Termin można ustawić tylko dla zadania jednorazowego.");
        }

        TaskValidator.ValidatePenalty(request.PenaltyPoints);

        var task = new TaskItem
        {
            Id = TaskItem.NewId(),
            UserId = userId,
            Title = TaskValidator.NormalizeTitle(request.Title),
            Description = TaskValidator.NormalizeDescription(request.Description),
            AllocationMode = request.AllocationMode,
            IsRecurringDaily = request.IsRecurringDaily,
            DueDateLocal = request.DueDateLocal,
            CreatedAtUtc = utcNow,
        };

        if (request.Subtasks is { Count: > 0 } subtasks)
        {
            ApplyProject(task, subtasks);
        }
        else
        {
            ApplySingleTask(task, request, serverEstimate);
        }

        task.IsPenaltyEnabled = request.IsPenaltyEnabled;
        task.PenaltyPoints = request.IsPenaltyEnabled
            ? request.PenaltyPoints ?? PointsCalculator.CalculateDefaultPenalty(task.PointsReward)
            : 0;

        return task;
    }

    /// <summary>Stosuje edycję zadania. Punktów nagrody nie można zmieniać po utworzeniu.</summary>
    public static void ApplyUpdate(TaskItem task, UpdateTaskRequest request)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(request);

        TaskValidator.ValidatePenalty(request.PenaltyPoints);

        if (request.Title is not null)
        {
            task.Title = TaskValidator.NormalizeTitle(request.Title);
        }

        if (request.Description is not null)
        {
            task.Description = TaskValidator.NormalizeDescription(request.Description);
        }

        if (request.ClearDueDate == true)
        {
            task.DueDateLocal = null;
        }
        else if (request.DueDateLocal is not null)
        {
            if (task.IsRecurringDaily)
            {
                throw TaskValidator.Invalid("Termin można ustawić tylko dla zadania jednorazowego.");
            }

            task.DueDateLocal = request.DueDateLocal;
        }

        if (request.IsPenaltyEnabled is not null)
        {
            task.IsPenaltyEnabled = request.IsPenaltyEnabled.Value;
        }

        if (request.PenaltyPoints is not null)
        {
            task.PenaltyPoints = request.PenaltyPoints.Value;
        }

        if (!task.IsPenaltyEnabled)
        {
            task.PenaltyPoints = 0;
        }
        else if (task.PenaltyPoints == 0)
        {
            task.PenaltyPoints = PointsCalculator.CalculateDefaultPenalty(task.PointsReward);
        }
    }

    private static void ApplySingleTask(TaskItem task, CreateTaskRequest request, TaskEstimationResult? serverEstimate)
    {
        switch (request.AllocationMode)
        {
            case PointsAllocationMode.Manual:
                if (request.PointsReward is not (>= FocusConstants.ManualPointsMin and <= FocusConstants.ManualPointsMax))
                {
                    throw TaskValidator.Invalid($"Nagroda musi wynosić od {FocusConstants.ManualPointsMin} do {FocusConstants.ManualPointsMax} punktów.");
                }

                task.PointsReward = request.PointsReward.Value;
                task.EstimatedMinutes = request.EstimatedMinutes;
                break;

            case PointsAllocationMode.TimeBased:
                if (request.EstimatedMinutes is null)
                {
                    throw TaskValidator.Invalid("Podaj szacowany czas pracy.");
                }

                task.PointsReward = PointsCalculator.CalculateTimeBasedPoints(request.EstimatedMinutes.Value);
                task.EstimatedMinutes = request.EstimatedMinutes;
                break;

            case PointsAllocationMode.AiEstimated:
                if (serverEstimate is null)
                {
                    throw TaskValidator.Invalid("Brak wyceny serwera dla zadania AI.");
                }

                task.PointsReward = PointsCalculator.NormalizeAiPoints(serverEstimate.SuggestedPoints);
                task.EstimatedMinutes = serverEstimate.EstimatedMinutes;
                task.DifficultyLevel = serverEstimate.Difficulty;
                task.AiJustification = serverEstimate.Justification;
                break;

            default:
                throw TaskValidator.Invalid("Nieznany tryb punktów.");
        }
    }

    private static void ApplyProject(TaskItem task, List<CreateSubTaskRequest> subtasks)
    {
        if (subtasks.Count > FocusConstants.MaxSubtasksPerProject)
        {
            throw new FocusDomainException(
                ErrorCodes.LimitExceeded,
                $"Projekt może mieć najwyżej {FocusConstants.MaxSubtasksPerProject} podzadań.");
        }

        task.IsProject = true;
        task.Subtasks = subtasks.ConvertAll(CreateSubtask);
        task.PointsReward = task.Subtasks.Sum(s => s.PointsReward);
        task.CompletionBonusPoints = PointsCalculator.CalculateCompletionBonus(task.PointsReward);

        var minutes = task.Subtasks.Where(s => s.EstimatedMinutes is not null).ToList();
        task.EstimatedMinutes = minutes.Count > 0 ? minutes.Sum(s => s.EstimatedMinutes) : null;
    }

    private static SubTaskItem CreateSubtask(CreateSubTaskRequest request)
    {
        var title = TaskValidator.NormalizeTitle(request.Title, "Tytuł podzadania");

        if ((request.PointsReward is null) == (request.EstimatedMinutes is null))
        {
            throw TaskValidator.Invalid($"Podzadanie „{title}” musi mieć punkty albo minuty (dokładnie jedno z pól).");
        }

        if (request.PointsReward is { } points)
        {
            if (points is < FocusConstants.SubtaskPointsMin or > FocusConstants.SubtaskPointsMax)
            {
                throw TaskValidator.Invalid($"Podzadanie może być warte od {FocusConstants.SubtaskPointsMin} do {FocusConstants.SubtaskPointsMax} punktów.");
            }

            return new SubTaskItem { Id = SubTaskItem.NewId(), Title = title, PointsReward = points };
        }

        var minutes = request.EstimatedMinutes!.Value;
        if (minutes is < FocusConstants.SubtaskMinutesMin or > FocusConstants.SubtaskMinutesMax)
        {
            throw TaskValidator.Invalid($"Podzadanie może trwać od {FocusConstants.SubtaskMinutesMin} do {FocusConstants.SubtaskMinutesMax} minut. Dłuższą pracę podziel na kilka podzadań.");
        }

        return new SubTaskItem
        {
            Id = SubTaskItem.NewId(),
            Title = title,
            EstimatedMinutes = minutes,
            PointsReward = PointsCalculator.RoundMinutesToPoints(minutes),
        };
    }
}
