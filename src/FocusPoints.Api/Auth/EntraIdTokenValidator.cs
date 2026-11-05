using FocusPoints.Api.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace FocusPoints.Api.Auth;

/// <summary>Walidacja JWT Microsoft Entra External ID: wystawca, odbiorca i podpis z metadanych OIDC (klucze w cache).</summary>
public sealed class EntraIdTokenValidator
{
    private readonly JsonWebTokenHandler _handler = new() { MapInboundClaims = false };
    private readonly IOptions<AuthOptions> _options;
    private readonly Lazy<IConfigurationManager<OpenIdConnectConfiguration>> _configuration;

    public EntraIdTokenValidator(IOptions<AuthOptions> options)
        : this(options, null)
    {
    }

    internal EntraIdTokenValidator(IOptions<AuthOptions> options, IConfigurationManager<OpenIdConnectConfiguration>? configuration)
    {
        _options = options;
        _configuration = new Lazy<IConfigurationManager<OpenIdConnectConfiguration>>(
            () => configuration ?? new ConfigurationManager<OpenIdConnectConfiguration>(
                $"{options.Value.EntraAuthority?.TrimEnd('/')}/.well-known/openid-configuration",
                new OpenIdConnectConfigurationRetriever()));
    }

    public async Task<UserContext?> ValidateAsync(string token)
    {
        var audience = _options.Value.EntraAudience ?? string.Empty;
        var result = await _handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ConfigurationManager = (BaseConfigurationManager)_configuration.Value,
            ValidAudiences = [audience, $"api://{audience}"],
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
        }).ConfigureAwait(false);

        if (!result.IsValid || result.Claims.Text("oid") is not { } oid || string.IsNullOrEmpty(oid))
        {
            return null;
        }

        var email = result.Claims.Text("email")
            ?? result.Claims.Text("preferred_username");
        return new UserContext($"entra_{oid}", email, result.Claims.Text("name"));
    }
}
