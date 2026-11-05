using System.Globalization;
using FocusPoints.Api.Auth;
using FocusPoints.Api.Data;
using FocusPoints.Api.Http;
using FocusPoints.Api.Services;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace FocusPoints.Api.Functions;

public sealed class StateFunctions(
    IUserContextProvider users,
    FocusWorkspaceService workspace,
    IUserDataRepository repository,
    TimeProvider timeProvider)
{
    private const int DefaultHistoryDays = 7;
    private const int MaxHistoryDays = 30;

    [Function("GetState")]
    public async Task<IActionResult> GetState(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "state")] HttpRequest request,
        CancellationToken ct)
    {
        var user = await users.GetUserAsync(request).ConfigureAwait(false);
        return ApiResults.Ok(await workspace.GetStateAsync(user, ct).ConfigureAwait(false));
    }

    [Function("GetHistory")]
    public async Task<IActionResult> GetHistory(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "history")] HttpRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await users.GetUserAsync(request).ConfigureAwait(false);
        var days = ParseDays(request.Query["days"].ToString());
        var since = timeProvider.GetUtcNow().UtcDateTime.AddDays(-days);
        var entries = await repository.GetHistoryAsync(user.UserId, since, ct).ConfigureAwait(false);
        return ApiResults.Ok(new HistoryResponse(entries.ToList()));
    }

    [Function("UpdateSettings")]
    public async Task<IActionResult> UpdateSettings(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "settings")] HttpRequest request,
        CancellationToken ct)
    {
        var user = await users.GetUserAsync(request).ConfigureAwait(false);
        var body = await ApiResults.ReadBodyAsync<UpdateSettingsRequest>(request).ConfigureAwait(false);
        return ApiResults.Ok(await workspace.ExecuteAsync(user, WorkspaceMutations.UpdateSettings(body), ct).ConfigureAwait(false));
    }

    private static int ParseDays(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return DefaultHistoryDays;
        }

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var days) && days is >= 1 and <= MaxHistoryDays
            ? days
            : throw new FocusDomainException(ErrorCodes.ValidationFailed, $"Parametr days musi mieścić się w zakresie 1..{MaxHistoryDays}.");
    }
}
