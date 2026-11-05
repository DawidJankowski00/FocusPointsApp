using System.Reflection;
using FocusPoints.Api.Configuration;
using FocusPoints.Api.Http;
using FocusPoints.Shared.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Options;

namespace FocusPoints.Api.Functions;

public sealed class HealthFunction(
    TimeProvider timeProvider,
    IOptions<AuthOptions> auth,
    IOptions<AiEstimatorOptions> ai)
{
    [Function("Health")]
    public IActionResult Run([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "health")] HttpRequest request)
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
        return ApiResults.Ok(new HealthResponse(
            "ok",
            "none",
            "none",
            auth.Value.Mode,
            ai.Value.Provider,
            false,
            timeProvider.GetUtcNow().UtcDateTime,
            version));
    }
}
