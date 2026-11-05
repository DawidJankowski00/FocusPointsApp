using System.Reflection;
using FocusPoints.Api.Configuration;
using FocusPoints.Api.Data;
using FocusPoints.Api.Http;
using FocusPoints.Api.Realtime;
using FocusPoints.Shared.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Options;

namespace FocusPoints.Api.Functions;

public sealed class HealthFunction(
    TimeProvider timeProvider,
    IUserDataRepository repository,
    IRealtimeNotifier realtime,
    IOptions<AuthOptions> auth,
    IOptions<AiEstimatorOptions> ai)
{
    [Function("Health")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "health")] HttpRequest request,
        CancellationToken ct)
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
        var storage = await repository.CheckHealthAsync(ct).ConfigureAwait(false);

        return ApiResults.Ok(new HealthResponse(
            "ok",
            storage.Storage,
            storage.Status,
            auth.Value.Mode,
            ai.Value.Provider,
            realtime.IsEnabled,
            timeProvider.GetUtcNow().UtcDateTime,
            version));
    }
}
