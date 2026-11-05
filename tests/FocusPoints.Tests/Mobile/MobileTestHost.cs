using System.Net;
using System.Text;
using System.Text.Json;
using FocusPoints.Mobile.Core.Services;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Serialization;
using Microsoft.Extensions.Time.Testing;

namespace FocusPoints.Tests.Mobile;

/// <summary>Prawdziwy klient, SQLite i stan RAM; atakujemy tylko sieć stubem HttpMessageHandler.</summary>
public sealed class MobileTestHost : IDisposable
{
    public static readonly DateTimeOffset Start = new(2026, 11, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"fp-mobile-{Guid.NewGuid():N}.db3");
    private readonly HttpClient _http;

    public MobileTestHost()
    {
        Clock = new FakeTimeProvider(Start);
        BlockState = new InMemoryBlockState(Clock);
        Cache = new LocalCacheDatabase(_path, BlockState);
        Handler = new StubHandler();
        _http = new HttpClient(Handler);
        Api = new FocusMobileApiClient(_http, Cache, BlockState, Clock, "http://api.test/api") { DeviceTimeZoneId = () => "Europe/Warsaw" };
    }

    public FakeTimeProvider Clock { get; }
    public InMemoryBlockState BlockState { get; }
    public LocalCacheDatabase Cache { get; }
    public StubHandler Handler { get; }
    public FocusMobileApiClient Api { get; }

    public Task SignInAsync(string token = "tok") =>
        Cache.SaveSessionAsync(new MobileAuthSession(token, "dev_1", "a@b.c", Start.UtcDateTime.AddDays(30), "LocalDev"));

    public UserStateResponse NewState(int points = 40, string timeZoneId = "Europe/Warsaw", List<TaskItem>? tasks = null, List<BlockedTarget>? targets = null, List<UnlockSession>? unlocks = null) => new(
        new UserProfile { Id = "profile_dev_1", UserId = "dev_1", CurrentPoints = points, TimeZoneId = timeZoneId },
        tasks ?? [],
        targets ?? [],
        unlocks ?? [],
        Clock.GetUtcNow().UtcDateTime,
        DateOnly.FromDateTime(Clock.GetUtcNow().UtcDateTime),
        points < 0);

    public void Dispose()
    {
        _http.Dispose();
        Handler.Dispose();
        Cache.Dispose();
        File.Delete(_path);
    }

    public sealed class StubHandler : HttpMessageHandler
    {
        public List<(HttpMethod Method, string Path, string? Body, string? Authorization)> Requests { get; } = [];

        public Func<HttpRequestMessage, Task<HttpResponseMessage>>? Respond { get; set; }

        public static HttpResponseMessage Json<T>(T value, HttpStatusCode status = HttpStatusCode.OK) => new(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(value, FocusJson.Options), Encoding.UTF8, "application/json"),
        };

        public static HttpResponseMessage Error(HttpStatusCode status, string code, string message) =>
            Json(new ApiError(code, message, "c"), status);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.Method, request.RequestUri!.PathAndQuery, body, request.Headers.Authorization?.ToString()));
            return await (Respond ?? throw new InvalidOperationException("Brak odpowiedzi stuba."))(request);
        }
    }
}
