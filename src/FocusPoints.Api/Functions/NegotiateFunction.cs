using FocusPoints.Api.Auth;
using FocusPoints.Api.Http;
using FocusPoints.Api.Realtime;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace FocusPoints.Api.Functions;

public sealed class NegotiateFunction(IUserContextProvider users, IRealtimeNotifier realtime)
{
    [Function("Negotiate")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "negotiate")] HttpRequest request)
    {
        var user = await users.GetUserAsync(request).ConfigureAwait(false);
        return ApiResults.Ok(realtime.Negotiate(user.UserId));
    }
}
