using FocusPoints.Api.Auth;
using FocusPoints.Api.Http;
using FocusPoints.Api.Services;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace FocusPoints.Api.Functions;

public sealed class TaskFunctions(
    IUserContextProvider users,
    FocusWorkspaceService workspace,
    ITaskPointsEstimator estimator)
{
    [Function("CreateTask")]
    public async Task<IActionResult> Create(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "tasks")] HttpRequest request,
        CancellationToken ct)
    {
        var user = await users.GetUserAsync(request).ConfigureAwait(false);
        var body = await ApiResults.ReadBodyAsync<CreateTaskRequest>(request).ConfigureAwait(false);

        // Server-Authoritative: punkty AI zawsze wycenia serwer, wartość od klienta jest ignorowana.
        TaskEstimationResult? estimate = null;
        if (body.AllocationMode == PointsAllocationMode.AiEstimated && body.Subtasks is not { Count: > 0 })
        {
            var estimation = new TaskEstimationRequest(body.Title, body.Description, false);
            estimate = await estimator.EstimateAsync(user.UserId, estimation, ct).ConfigureAwait(false);
        }

        var response = await workspace.ExecuteAsync(user, WorkspaceMutations.CreateTask(body, estimate), ct).ConfigureAwait(false);
        return ApiResults.Created(response);
    }

    [Function("UpdateTask")]
    public async Task<IActionResult> Update(
        [HttpTrigger(AuthorizationLevel.Anonymous, "patch", Route = "tasks/{id}")] HttpRequest request,
        string id,
        CancellationToken ct)
    {
        var user = await users.GetUserAsync(request).ConfigureAwait(false);
        var body = await ApiResults.ReadBodyAsync<UpdateTaskRequest>(request).ConfigureAwait(false);
        return ApiResults.Ok(await workspace.ExecuteAsync(user, WorkspaceMutations.UpdateTask(id, body), ct).ConfigureAwait(false));
    }

    [Function("DeleteTask")]
    public async Task<IActionResult> Delete(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "tasks/{id}")] HttpRequest request,
        string id,
        CancellationToken ct)
    {
        var user = await users.GetUserAsync(request).ConfigureAwait(false);
        return ApiResults.Ok(await workspace.ExecuteAsync(user, WorkspaceMutations.DeleteTask(id), ct).ConfigureAwait(false));
    }

    [Function("CompleteTask")]
    public async Task<IActionResult> Complete(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "tasks/{id}/complete")] HttpRequest request,
        string id,
        CancellationToken ct)
    {
        var user = await users.GetUserAsync(request).ConfigureAwait(false);
        var response = await workspace.ExecuteAsync(user, (aggregate, utcNow) => PointsLedgerService.CompleteTask(aggregate, id, utcNow), ct).ConfigureAwait(false);
        return ApiResults.Ok(response);
    }

    [Function("CompleteSubtask")]
    public async Task<IActionResult> CompleteSubtask(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "tasks/{taskId}/subtasks/{subtaskId}/complete")] HttpRequest request,
        string taskId,
        string subtaskId,
        CancellationToken ct)
    {
        var user = await users.GetUserAsync(request).ConfigureAwait(false);
        var response = await workspace.ExecuteAsync(user, (aggregate, utcNow) => PointsLedgerService.CompleteSubtask(aggregate, taskId, subtaskId, utcNow), ct).ConfigureAwait(false);
        return ApiResults.Ok(response);
    }
}
