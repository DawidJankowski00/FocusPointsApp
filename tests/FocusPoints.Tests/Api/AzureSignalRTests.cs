using System.Net;
using System.Text.Json.Nodes;
using FocusPoints.Api.Configuration;
using FocusPoints.Api.Realtime;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FocusPoints.Tests.Api;

public class AzureSignalRTests
{
    private const string Connection = "Endpoint=https://fp.service.signalr.net/;AccessKey=klucz-testowy-o-dlugosci-co-najmniej-32-znakow;Version=1.0;";
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 18, 0, 0, TimeSpan.Zero);

    private sealed class StubFactory(HttpStatusCode status) : IHttpClientFactory
    {
        public HttpRequestMessage? Request { get; private set; }
        public string? Body { get; private set; }

        public HttpClient CreateClient(string name) => new(new Handler(this, status));

        private sealed class Handler(StubFactory owner, HttpStatusCode status) : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                owner.Request = request;
                owner.Body = await request.Content!.ReadAsStringAsync(cancellationToken);
                return new HttpResponseMessage(status);
            }
        }
    }

    private static AzureSignalRRealtimeNotifier Create(StubFactory? factory = null, string connection = Connection) => new(
        Options.Create(new SignalROptions { ConnectionString = connection }),
        factory ?? new StubFactory(HttpStatusCode.Accepted),
        new FakeTimeProvider(Now));

    [Fact]
    public void Negotiate_ReturnsClientUrl_AndUserToken()
    {
        var notifier = Create();

        var response = notifier.Negotiate("dev_abc");

        Assert.True(notifier.IsEnabled);
        Assert.True(response.Enabled);
        Assert.Equal("https://fp.service.signalr.net/client/?hub=focuspoints", response.Url);

        var token = new JsonWebToken(response.AccessToken);
        Assert.Equal("dev_abc", token.GetClaim("nameid").Value);
        Assert.Equal(response.Url, Assert.Single(token.Audiences));
        Assert.Equal(Now.UtcDateTime.AddHours(1), token.ValidTo);
        Assert.Equal("HS256", token.Alg);
    }

    [Fact]
    public async Task Notify_PostsStateChanged_ToUserEndpoint()
    {
        var factory = new StubFactory(HttpStatusCode.Accepted);

        await Create(factory).NotifyStateChangedAsync("dev_abc", CancellationToken.None);

        var expectedUrl = "https://fp.service.signalr.net/api/v1/hubs/focuspoints/users/dev_abc";
        Assert.Equal(expectedUrl, factory.Request!.RequestUri!.ToString());
        Assert.Equal(HttpMethod.Post, factory.Request.Method);
        Assert.Equal("Bearer", factory.Request.Headers.Authorization!.Scheme);

        var token = new JsonWebToken(factory.Request.Headers.Authorization.Parameter);
        Assert.Equal(expectedUrl, Assert.Single(token.Audiences));

        var body = JsonNode.Parse(factory.Body!)!;
        Assert.Equal("stateChanged", body["target"]!.GetValue<string>());
        Assert.Single(body["arguments"]!.AsArray());
    }

    [Fact]
    public async Task Notify_ServiceError_Throws_SoWorkspaceCanLogIt() =>
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Create(new StubFactory(HttpStatusCode.InternalServerError)).NotifyStateChangedAsync("u", CancellationToken.None));

    [Theory]
    [InlineData("")]
    [InlineData("Endpoint=https://fp.service.signalr.net/")]
    [InlineData("AccessKey=abc")]
    public void InvalidConnectionString_IsRejected(string connection) =>
        Assert.Throws<ArgumentException>(() => Create(connection: connection));
}
