using Microsoft.AspNetCore.Http;

namespace FocusPoints.Api.Auth;

public sealed record UserContext(string UserId, string? Email, string? DisplayName);

public interface IUserContextProvider
{
    /// <summary>Tożsamość z tokenu żądania. Brak lub zły token kończy się błędem UNAUTHENTICATED.</summary>
    Task<UserContext> GetUserAsync(HttpRequest request);
}
