using FocusPoints.Api.Auth;
using FocusPoints.Api.Http;
using FocusPoints.Api.Services;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace FocusPoints.Api.Functions;

public sealed class TargetFunctions(IUserContextProvider users, FocusWorkspaceService workspace)
{
    [Function("CreateTarget")]
    public async Task<IActionResult> Create(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "targets")] HttpRequest request,
        CancellationToken ct)
    {
        var user = await users.GetUserAsync(request).ConfigureAwait(false);
        var body = await ApiResults.ReadBodyAsync<CreateBlockedTargetRequest>(request).ConfigureAwait(false);
        return ApiResults.Created(await workspace.ExecuteAsync(user, WorkspaceMutations.CreateTarget(body), ct).ConfigureAwait(false));
    }

    [Function("UpdateTarget")]
    public async Task<IActionResult> Update(
        [HttpTrigger(AuthorizationLevel.Anonymous, "patch", Route = "targets/{id}")] HttpRequest request,
        string id,
        CancellationToken ct)
    {
        var user = await users.GetUserAsync(request).ConfigureAwait(false);
        var body = await ApiResults.ReadBodyAsync<UpdateBlockedTargetRequest>(request).ConfigureAwait(false);
        return ApiResults.Ok(await workspace.ExecuteAsync(user, WorkspaceMutations.UpdateTarget(id, body), ct).ConfigureAwait(false));
    }

    [Function("DeleteTarget")]
    public async Task<IActionResult> Delete(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "targets/{id}")] HttpRequest request,
        string id,
        CancellationToken ct)
    {
        var user = await users.GetUserAsync(request).ConfigureAwait(false);
        return ApiResults.Ok(await workspace.ExecuteAsync(user, WorkspaceMutations.DeleteTarget(id), ct).ConfigureAwait(false));
    }

    [Function("PurchaseUnlock")]
    public async Task<IActionResult> Purchase(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "unlocks/purchase")] HttpRequest request,
        CancellationToken ct)
    {
        var user = await users.GetUserAsync(request).ConfigureAwait(false);
        var body = await ApiResults.ReadBodyAsync<PurchaseUnlockRequest>(request).ConfigureAwait(false);
        var response = await workspace.ExecuteAsync(
            user,
            (aggregate, utcNow) => PointsLedgerService.PurchaseUnlock(aggregate, body.TargetId, body.Minutes, utcNow),
            ct).ConfigureAwait(false);
        return ApiResults.Ok(response);
    }
}
