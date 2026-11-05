using System.Text.RegularExpressions;
using FocusPoints.Api.Configuration;
using FocusPoints.Shared.Errors;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace FocusPoints.Api.Auth;

public sealed partial class UserContextProvider(
    IOptions<AuthOptions> options,
    LocalDevTokenService localDevTokens,
    EntraIdTokenValidator entraTokens) : IUserContextProvider
{
    public const string DevUserHeader = "X-Dev-UserId";
    private const string BearerPrefix = "Bearer ";

    public async Task<UserContext> GetUserAsync(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var isLocalDev = options.Value.Mode == AuthOptions.LocalDev;
        var authorization = request.Headers.Authorization.ToString();

        if (authorization.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var token = authorization[BearerPrefix.Length..].Trim();
            var user = isLocalDev
                ? await localDevTokens.ValidateAsync(token).ConfigureAwait(false)
                : await entraTokens.ValidateAsync(token).ConfigureAwait(false);
            return user ?? throw Unauthenticated("Token jest niepoprawny lub wygasł.");
        }

        // Nagłówek testowy istnieje tylko w trybie LocalDev.
        if (isLocalDev && request.Headers.TryGetValue(DevUserHeader, out var devUser))
        {
            var userId = devUser.ToString();
            return DevUserIdRegex().IsMatch(userId)
                ? new UserContext(userId, null, null)
                : throw Unauthenticated($"Niepoprawny nagłówek {DevUserHeader}.");
        }

        throw Unauthenticated("Brak tokenu autoryzacji.");
    }

    private static FocusDomainException Unauthenticated(string message) =>
        new(ErrorCodes.Unauthenticated, message);

    // userId trafia do klucza partycji i identyfikatorów dokumentów Cosmos DB.
    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex DevUserIdRegex();
}
