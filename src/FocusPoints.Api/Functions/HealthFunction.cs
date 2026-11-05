using System.Reflection;
using System.Text.Json;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace FocusPoints.Api.Functions;

public sealed class HealthFunction(TimeProvider timeProvider)
{
    [Function("Health")]
    public IActionResult Run([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "health")] HttpRequest request)
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
        var health = new HealthResponse("ok", "none", "none", "none", "none", false, timeProvider.GetUtcNow().UtcDateTime, version);
        return new ContentResult
        {
            Content = JsonSerializer.Serialize(health, FocusJson.Options),
            ContentType = "application/json",
            StatusCode = StatusCodes.Status200OK,
        };
    }
}
