using System.Security.Cryptography;
using FocusPoints.Api.Auth;
using FocusPoints.Api.Configuration;
using FocusPoints.Shared.Errors;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace FocusPoints.Tests.Api;

public class AuthTests
{
    private const string Key = "klucz-testowy-o-dlugosci-co-najmniej-32-znakow";
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 18, 0, 0, TimeSpan.Zero);

    private static IOptions<AuthOptions> LocalDev(string key = Key) =>
        Options.Create(new AuthOptions { Mode = AuthOptions.LocalDev, LocalJwtSigningKey = key });

    private static UserContextProvider Provider(TimeProvider? clock = null, IOptions<AuthOptions>? options = null, EntraIdTokenValidator? entra = null)
    {
        options ??= LocalDev();
        return new UserContextProvider(
            options,
            new LocalDevTokenService(options, clock ?? new FakeTimeProvider(Now)),
            entra ?? new EntraIdTokenValidator(options));
    }

    private static HttpRequest Request(string? bearer = null, string? devUser = null)
    {
        var request = new DefaultHttpContext().Request;
        if (bearer is not null)
        {
            request.Headers.Authorization = $"Bearer {bearer}";
        }

        if (devUser is not null)
        {
            request.Headers[UserContextProvider.DevUserHeader] = devUser;
        }

        return request;
    }

    private static async Task AssertUnauthenticated(Func<Task> action)
    {
        var ex = await Assert.ThrowsAsync<FocusDomainException>(action);
        Assert.Equal(ErrorCodes.Unauthenticated, ex.ErrorCode);
    }

    [Fact]
    public async Task IssuedToken_PassesValidation()
    {
        var login = new LocalDevTokenService(LocalDev(), new FakeTimeProvider(Now)).IssueToken("Test@FocusPoints.local", "Tester");

        var user = await Provider().GetUserAsync(Request(login.Token));

        Assert.Equal(login.UserId, user.UserId);
        Assert.Equal("Test@FocusPoints.local", user.Email);
        Assert.Equal("Tester", user.DisplayName);
        Assert.Equal(Now.UtcDateTime.AddDays(30), login.ExpiresAtUtc);
    }

    [Fact]
    public async Task TokenSignedWithOtherKey_IsRejected()
    {
        var other = new LocalDevTokenService(LocalDev("inny-klucz-testowy-o-dlugosci-co-najmniej-32"), new FakeTimeProvider(Now));
        var login = other.IssueToken("a@b.c", null);

        await AssertUnauthenticated(() => Provider().GetUserAsync(Request(login.Token)));
    }

    [Fact]
    public async Task ExpiredToken_IsRejected()
    {
        var login = new LocalDevTokenService(LocalDev(), new FakeTimeProvider(Now.AddDays(-31))).IssueToken("a@b.c", null);

        await AssertUnauthenticated(() => Provider().GetUserAsync(Request(login.Token)));
    }

    [Fact]
    public async Task GarbageToken_And_MissingHeader_AreRejected()
    {
        await AssertUnauthenticated(() => Provider().GetUserAsync(Request("to-nie-jest-jwt")));
        await AssertUnauthenticated(() => Provider().GetUserAsync(Request()));
    }

    [Fact]
    public void SameEmailInDifferentCase_GivesSameUserId()
    {
        var id = LocalDevTokenService.UserIdFromEmail("Test@FocusPoints.LOCAL");
        Assert.Equal(id, LocalDevTokenService.UserIdFromEmail(" test@focuspoints.local "));
        Assert.StartsWith("dev_", id, StringComparison.Ordinal);
        Assert.Equal(20, id.Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("bez-malpy")]
    [InlineData(null)]
    public void IssueToken_InvalidEmail_Fails(string? email)
    {
        var ex = Assert.Throws<FocusDomainException>(() => new LocalDevTokenService(LocalDev(), new FakeTimeProvider(Now)).IssueToken(email, null));
        Assert.Equal(ErrorCodes.ValidationFailed, ex.ErrorCode);
    }

    [Fact]
    public async Task DevHeader_WorksInLocalDev_AndIsValidated()
    {
        var user = await Provider().GetUserAsync(Request(devUser: "dev_tester"));
        Assert.Equal("dev_tester", user.UserId);

        await AssertUnauthenticated(() => Provider().GetUserAsync(Request(devUser: "zly/uzytkownik")));
    }

    private static IOptions<AuthOptions> Entra() => Options.Create(new AuthOptions
    {
        Mode = AuthOptions.EntraId,
        EntraAuthority = "https://tenant.ciamlogin.com/id/v2.0",
        EntraAudience = "api-client-id",
    });

    private sealed class FixedConfiguration(OpenIdConnectConfiguration configuration)
        : BaseConfigurationManager, IConfigurationManager<OpenIdConnectConfiguration>
    {
        public Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel) => Task.FromResult(configuration);

        public override Task<BaseConfiguration> GetBaseConfigurationAsync(CancellationToken cancel) =>
            Task.FromResult<BaseConfiguration>(configuration);

        public override void RequestRefresh()
        {
        }
    }

    private static string SignEntraToken(RSA rsa, string issuer, string audience, string? oid = "oid-1")
    {
        var claims = new Dictionary<string, object> { ["email"] = "a@b.c" };
        if (oid is not null)
        {
            claims["oid"] = oid;
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Claims = claims,
            Expires = DateTime.UtcNow.AddHours(1),
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256),
        });
    }

    private static UserContextProvider EntraProvider(RSA rsa, string issuer)
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = issuer };
        configuration.SigningKeys.Add(new RsaSecurityKey(rsa));
        return Provider(options: Entra(), entra: new EntraIdTokenValidator(Entra(), new FixedConfiguration(configuration)));
    }

    [Fact]
    public async Task EntraToken_Valid_MapsOidToUserId()
    {
        using var rsa = RSA.Create(2048);
        var token = SignEntraToken(rsa, "https://issuer", "api-client-id");

        var user = await EntraProvider(rsa, "https://issuer").GetUserAsync(Request(token));

        Assert.Equal("entra_oid-1", user.UserId);
        Assert.Equal("a@b.c", user.Email);
    }

    [Fact]
    public async Task EntraToken_WrongAudienceIssuerOrKey_IsRejected()
    {
        using var rsa = RSA.Create(2048);
        using var otherRsa = RSA.Create(2048);
        var provider = EntraProvider(rsa, "https://issuer");

        await AssertUnauthenticated(() => provider.GetUserAsync(Request(SignEntraToken(rsa, "https://issuer", "inna-aplikacja"))));
        await AssertUnauthenticated(() => provider.GetUserAsync(Request(SignEntraToken(rsa, "https://inny", "api-client-id"))));
        await AssertUnauthenticated(() => provider.GetUserAsync(Request(SignEntraToken(otherRsa, "https://issuer", "api-client-id"))));
        await AssertUnauthenticated(() => provider.GetUserAsync(Request(SignEntraToken(rsa, "https://issuer", "api-client-id", oid: null))));
    }

    [Fact]
    public async Task EntraMode_IgnoresDevHeader() =>
        await AssertUnauthenticated(() => Provider(options: Entra()).GetUserAsync(Request(devUser: "dev_tester")));
}
