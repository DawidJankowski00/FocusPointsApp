using FocusPoints.Api.Auth;
using FocusPoints.Api.Http;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace FocusPoints.Api.Functions;

public sealed class EstimateFunction(IUserContextProvider users, ITaskPointsEstimator estimator)
{
    [Function("EstimateTask")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "tasks/estimate")] HttpRequest request,
        CancellationToken ct)
    {
        var user = await users.GetUserAsync(request).ConfigureAwait(false);
        var body = await ApiResults.ReadBodyAsync<TaskEstimationRequest>(request).ConfigureAwait(false);
        return ApiResults.Ok(await estimator.EstimateAsync(user.UserId, body, ct).ConfigureAwait(false));
    }
}
