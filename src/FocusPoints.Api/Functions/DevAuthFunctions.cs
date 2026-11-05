using FocusPoints.Api.Auth;
using FocusPoints.Api.Configuration;
using FocusPoints.Api.Http;
using FocusPoints.Shared.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Options;

namespace FocusPoints.Api.Functions;

public sealed class DevAuthFunctions(IOptions<AuthOptions> options, LocalDevTokenService tokens)
{
    [Function("DevLogin")]
    public async Task<IActionResult> Login([HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "dev/login")] HttpRequest request)
    {
        if (options.Value.Mode != AuthOptions.LocalDev)
        {
            return new NotFoundResult();
        }

        var body = await ApiResults.ReadBodyAsync<DevLoginRequest>(request).ConfigureAwait(false);
        return ApiResults.Ok(tokens.IssueToken(body.Email, body.DisplayName));
    }
}
