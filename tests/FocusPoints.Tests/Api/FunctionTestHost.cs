using System.Text;
using System.Text.Json;
using FocusPoints.Api.Auth;
using FocusPoints.Api.Configuration;
using FocusPoints.Api.Data;
using FocusPoints.Api.Realtime;
using FocusPoints.Api.Services;
using FocusPoints.Shared.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace FocusPoints.Tests.Api;

/// <summary>Zależności funkcji HTTP na repozytorium InMemory i sztucznym zegarze.</summary>
public sealed class FunctionTestHost : IDisposable
{
    public FunctionTestHost()
    {
        var auth = Options.Create(new AuthOptions { Mode = AuthOptions.LocalDev, LocalJwtSigningKey = new string('k', 32) });
        Clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 4, 12, 0, 0, TimeSpan.Zero));
        Repository = new InMemoryUserDataRepository(Options.Create(new StorageOptions()), Clock, NullLogger<InMemoryUserDataRepository>.Instance);
        Users = new UserContextProvider(auth, new LocalDevTokenService(auth, Clock), new EntraIdTokenValidator(auth));
        Workspace = new FocusWorkspaceService(Repository, new NoOpRealtimeNotifier(), Clock, NullLogger<FocusWorkspaceService>.Instance);
    }

    public FakeTimeProvider Clock { get; }
    public InMemoryUserDataRepository Repository { get; }
    public UserContextProvider Users { get; }
    public FocusWorkspaceService Workspace { get; }

    public void Dispose() => Repository.Dispose();

    public static HttpRequest Request(string? body = null, string? query = null, string user = "dev_test")
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[UserContextProvider.DevUserHeader] = user;
        context.Request.QueryString = new QueryString(query ?? string.Empty);
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body ?? string.Empty));
        return context.Request;
    }

    public static T Read<T>(IActionResult result, int expectedStatus = 200)
    {
        var content = Assert.IsType<ContentResult>(result);
        Assert.Equal(expectedStatus, content.StatusCode);
        return JsonSerializer.Deserialize<T>(content.Content!, FocusJson.Options)!;
    }
}
