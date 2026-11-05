using FocusPoints.Shared;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Services;

namespace FocusPoints.Api.Services;

public static partial class WorkspaceMutations
{
    public static FocusWorkspaceService.Mutation CreateTask(CreateTaskRequest request, TaskEstimationResult? serverEstimate) =>
        (aggregate, utcNow) =>
        {
            // Aktywne zadania zmienia każde rozliczenie dnia, więc ich liczba musi mieścić się w jednym batchu.
            if (aggregate.Tasks.Count(t => t.IsRecurringDaily || !t.IsCompleted) >= FocusConstants.MaxActiveTasks)
            {
                throw new FocusDomainException(ErrorCodes.LimitExceeded, $"Możesz mieć najwyżej {FocusConstants.MaxActiveTasks} aktywnych zadań.");
            }

            var task = TaskItemFactory.Create(request, serverEstimate, aggregate.Profile.UserId, utcNow);
            aggregate.Tasks.Add(task);

            var result = new DomainResult { Message = $"Utworzono: {task.Title}" };
            result.MarkChanged(task);
            return result;
        };

    public static FocusWorkspaceService.Mutation UpdateTask(string taskId, UpdateTaskRequest request) =>
        (aggregate, _) =>
        {
            var task = FindTask(aggregate, taskId);
            TaskItemFactory.ApplyUpdate(task, request);

            var result = new DomainResult { Message = $"Zapisano: {task.Title}" };
            result.MarkChanged(task);
            return result;
        };

    /// <summary>Usunięcie nie zwraca punktów i nie nalicza kary.</summary>
    public static FocusWorkspaceService.Mutation DeleteTask(string taskId) =>
        (aggregate, _) =>
        {
            var task = FindTask(aggregate, taskId);
            aggregate.Tasks.Remove(task);

            var result = new DomainResult { Message = $"Usunięto: {task.Title}" };
            result.DeletedTaskIds.Add(task.Id);
            return result;
        };

    private static TaskItem FindTask(UserAggregate aggregate, string taskId) =>
        aggregate.Tasks.Find(t => t.Id == taskId)
        ?? throw new FocusDomainException(ErrorCodes.TaskNotFound, "Nie znaleziono zadania.");
}
