using System.Security.Cryptography;
using System.Text;
using FocusPoints.Api.Configuration;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FocusPoints.Api.Auth;

/// <summary>Tokeny HS256 trybu LocalDev: ten sam e-mail to ten sam użytkownik na telefonie i w Chrome.</summary>
public sealed class LocalDevTokenService(IOptions<AuthOptions> options, TimeProvider timeProvider)
{
    private const string Issuer = "focuspoints-localdev";
    private const string Audience = "focuspoints-api";
    private const int MaxEmailLength = 254;
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromDays(30);

    private readonly JsonWebTokenHandler _handler = new() { MapInboundClaims = false };

    public DevLoginResponse IssueToken(string? email, string? displayName)
    {
        var normalized = email?.Trim() ?? string.Empty;
        if (normalized.Length is 0 or > MaxEmailLength || !normalized.Contains('@', StringComparison.Ordinal))
        {
            throw new FocusDomainException(ErrorCodes.ValidationFailed, "Podaj poprawny adres e-mail.");
        }

        var userId = UserIdFromEmail(normalized);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var expires = now + TokenLifetime;

        var claims = new Dictionary<string, object>
        {
            ["sub"] = userId,
            ["email"] = normalized,
        };
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            claims["name"] = displayName.Trim();
        }

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Claims = claims,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(SigningKey(), SecurityAlgorithms.HmacSha256),
        });

        return new DevLoginResponse(token, userId, normalized, expires);
    }

    public async Task<UserContext?> ValidateAsync(string token)
    {
        var result = await _handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = Issuer,
            ValidAudience = Audience,
            IssuerSigningKey = SigningKey(),
            ClockSkew = TimeSpan.Zero,
            LifetimeValidator = (notBefore, expires, _, _) =>
            {
                var now = timeProvider.GetUtcNow().UtcDateTime;
                return (notBefore is null || notBefore <= now) && expires > now;
            },
        }).ConfigureAwait(false);

        if (!result.IsValid || result.Claims.Text("sub") is not { } userId)
        {
            return null;
        }

        return new UserContext(userId, result.Claims.Text("email"), result.Claims.Text("name"));
    }

    public static string UserIdFromEmail(string email)
    {
        ArgumentNullException.ThrowIfNull(email);

#pragma warning disable CA1308 // Identyfikator jest skrótem; forma małych liter wynika z kontraktu.
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant()));
        return "dev_" + Convert.ToHexStringLower(bytes)[..16];
#pragma warning restore CA1308
    }

    private SymmetricSecurityKey SigningKey() =>
        new(Encoding.UTF8.GetBytes(options.Value.LocalJwtSigningKey ?? string.Empty));
}
