namespace FocusPoints.Api.Auth;

internal static class ClaimsExtensions
{
    public static string? Text(this IDictionary<string, object> claims, string name) =>
        claims.TryGetValue(name, out var value) ? value as string : null;
}
