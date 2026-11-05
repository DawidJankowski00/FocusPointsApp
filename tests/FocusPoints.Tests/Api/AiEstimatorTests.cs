using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using FocusPoints.Api.Configuration;
using FocusPoints.Api.Functions;
using FocusPoints.Api.Services.Ai;
using FocusPoints.Shared;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FocusPoints.Tests.Api;

public sealed class AiEstimatorTests : IDisposable
{
    private const string ValidModelJson = """
        {"points":41,"minutes":60,"difficulty":"Hard","justification":"Analiza danych.","subtasks":[{"title":"A","minutes":10},{"title":"B","minutes":500},{"title":"C","minutes":1}]}
        """;

    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    public void Dispose() => _cache.Dispose();

    private sealed class StubFactory(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : IHttpClientFactory
    {
        public int Calls { get; private set; }
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastBody { get; private set; }

        public HttpClient CreateClient(string name) => new(new StubHandler(async (request, ct) =>
        {
            Calls++;
            LastRequest = request;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return await handler(request, ct);
        }));

        private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handle) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => handle(request, cancellationToken);
        }
    }

    private static string Wrap(string content) =>
        new JsonObject { ["choices"] = new JsonArray(new JsonObject { ["message"] = new JsonObject { ["content"] = content } }) }.ToJsonString();

    private static StubFactory Respond(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new((_, _) => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") }));

    private ResilientTaskEstimator Resilient(StubFactory factory, string provider = AiEstimatorOptions.OpenAiCompatible, Uri? endpoint = null)
    {
        var options = Options.Create(new AiEstimatorOptions
        {
            Provider = provider,
            Endpoint = endpoint ?? new Uri("https://llm.test/chat/completions"),
            ApiKey = "klucz-testowy",
            Model = "model-testowy",
        });
        var openAi = new OpenAiCompatibleTaskEstimator(factory, options, TimeSpan.FromMilliseconds(100));
        return new ResilientTaskEstimator(options, openAi, _cache, NullLogger<ResilientTaskEstimator>.Instance);
    }

    private static TaskEstimationRequest Raport(bool split = false) => new("Przygotować raport kwartalny", null, split);

    [Fact]
    public void Heuristic_IsDeterministic()
    {
        Assert.Equal(
            HeuristicLocalTaskEstimator.Estimate(Raport(true)).SuggestedPoints,
            HeuristicLocalTaskEstimator.Estimate(Raport(true)).SuggestedPoints);
    }

    [Theory]
    [InlineData("Przygotować raport kwartalny", 53)] // (15 + 3*2) * 2.5
    [InlineData("Szybki mail", 10)] // (15 + 2*2) * 0.5
    [InlineData("Zakupy spożywcze", 19)] // (15 + 2*2) * 1.0
    [InlineData("Trening siłowy", 29)] // (15 + 2*2) * 1.5
    [InlineData("Coś zupełnie innego", 21)] // bez słów kluczowych
    public void Heuristic_AppliesKeywordMultipliers(string title, int expectedMinutes) =>
        Assert.Equal(expectedMinutes, HeuristicLocalTaskEstimator.Estimate(new TaskEstimationRequest(title, null, false)).EstimatedMinutes);

    [Fact]
    public void Heuristic_IgnoresCaseAndPolishCharacters()
    {
        var result = HeuristicLocalTaskEstimator.Estimate(new TaskEstimationRequest("SPRZĄTANIE łazienki", null, false));
        Assert.Contains("sprzatanie", result.Justification, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(10, TaskDifficulty.Trivial)]
    [InlineData(30, TaskDifficulty.Easy)]
    [InlineData(60, TaskDifficulty.Medium)]
    [InlineData(150, TaskDifficulty.Hard)]
    [InlineData(151, TaskDifficulty.Epic)]
    public void Heuristic_DifficultyFromMinutes(int minutes, TaskDifficulty expected) =>
        Assert.Equal(expected, HeuristicLocalTaskEstimator.DifficultyFor(minutes));

    [Theory]
    [InlineData(1)]
    [InlineData(40)]
    [InlineData(200)]
    public void Heuristic_PointsAreEvenAndInRange_AndSplitHasValidSteps(int words)
    {
        var title = string.Join(' ', Enumerable.Repeat("projekt", words));
        var result = HeuristicLocalTaskEstimator.Estimate(new TaskEstimationRequest(title, null, true));

        Assert.Equal(0, result.SuggestedPoints % 2);
        Assert.InRange(result.SuggestedPoints, FocusConstants.AiPointsMin, FocusConstants.AiPointsMax);
        Assert.InRange(result.SuggestedSubtasks!.Count, FocusConstants.AiSubtasksMin, FocusConstants.AiSubtasksMax);
        Assert.All(result.SuggestedSubtasks, s => Assert.InRange(s.EstimatedMinutes, FocusConstants.SubtaskMinutesMin, FocusConstants.SubtaskMinutesMax));
        Assert.Equal("Przygotowanie", result.SuggestedSubtasks[0].Title);
        Assert.Equal("Weryfikacja", result.SuggestedSubtasks[^1].Title);
    }

    [Fact]
    public void Heuristic_WithoutSplit_HasNoSubtasks() =>
        Assert.Null(HeuristicLocalTaskEstimator.Estimate(Raport()).SuggestedSubtasks);

    [Fact]
    public async Task OpenAi_ValidResponse_IsNormalized()
    {
        var factory = Respond(Wrap(ValidModelJson));

        var result = await Resilient(factory).EstimateAsync("u", Raport(true), CancellationToken.None);

        Assert.Equal(AiEstimatorOptions.OpenAiCompatible, result.Provider);
        Assert.Equal(42, result.SuggestedPoints);
        Assert.Equal(TaskDifficulty.Hard, result.Difficulty);
        Assert.Equal([10, 182, 5], result.SuggestedSubtasks!.Select(s => s.EstimatedMinutes));
        Assert.Equal([7, 120, 3], result.SuggestedSubtasks!.Select(s => s.PointsReward));

        Assert.Equal("Bearer", factory.LastRequest!.Headers.Authorization!.Scheme);
        var payload = JsonNode.Parse(factory.LastBody!)!;
        Assert.Equal("model-testowy", payload["model"]!.GetValue<string>());
        Assert.Equal(0, payload["temperature"]!.GetValue<int>());
        Assert.Equal("json_object", payload["response_format"]!["type"]!.GetValue<string>());
    }

    [Fact]
    public async Task OpenAi_CodeFencedJson_IsAccepted()
    {
        var result = await Resilient(Respond(Wrap("```json\n" + ValidModelJson + "\n```"))).EstimateAsync("u", Raport(), CancellationToken.None);
        Assert.Equal(AiEstimatorOptions.OpenAiCompatible, result.Provider);
        Assert.Null(result.SuggestedSubtasks);
    }

    [Fact]
    public async Task OpenAi_ServerError_FallsBack()
    {
        var result = await Resilient(Respond("{}", HttpStatusCode.InternalServerError)).EstimateAsync("u", Raport(), CancellationToken.None);
        Assert.Equal(ResilientTaskEstimator.FallbackProvider, result.Provider);
    }

    [Theory]
    [InlineData("to nie jest json")]
    [InlineData("""{"choices":[]}""")]
    public async Task OpenAi_GarbageBody_FallsBack(string body)
    {
        var result = await Resilient(Respond(body)).EstimateAsync("u", Raport(), CancellationToken.None);
        Assert.Equal(ResilientTaskEstimator.FallbackProvider, result.Provider);
    }

    [Theory]
    [InlineData("nie json")]
    [InlineData("""{"minutes":10,"justification":"x"}""")]
    [InlineData("""{"points":10,"justification":"x"}""")]
    [InlineData("""{"points":10,"minutes":10}""")]
    public async Task OpenAi_InvalidModelContent_FallsBack(string content)
    {
        var result = await Resilient(Respond(Wrap(content))).EstimateAsync("u", Raport(), CancellationToken.None);
        Assert.Equal(ResilientTaskEstimator.FallbackProvider, result.Provider);
    }

    [Fact]
    public async Task OpenAi_TooFewSubtasks_FallsBack()
    {
        var content = """{"points":10,"minutes":10,"justification":"x","subtasks":[{"title":"A","minutes":5}]}""";
        var result = await Resilient(Respond(Wrap(content))).EstimateAsync("u", Raport(true), CancellationToken.None);
        Assert.Equal(ResilientTaskEstimator.FallbackProvider, result.Provider);
    }

    [Fact]
    public async Task OpenAi_Timeout_FallsBack()
    {
        var factory = new StubFactory(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage();
        });

        var result = await Resilient(factory).EstimateAsync("u", Raport(), CancellationToken.None);

        Assert.Equal(ResilientTaskEstimator.FallbackProvider, result.Provider);
    }

    [Fact]
    public async Task ClientCancellation_IsNotMaskedByFallback()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var factory = new StubFactory((_, ct) => Task.FromCanceled<HttpResponseMessage>(ct));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Resilient(factory).EstimateAsync("u", Raport(), cancelled.Token));
    }

    [Fact]
    public async Task HeuristicProvider_NeverCallsTheNetwork()
    {
        var factory = Respond(Wrap(ValidModelJson));
        var result = await Resilient(factory, AiEstimatorOptions.HeuristicLocal).EstimateAsync("u", Raport(), CancellationToken.None);

        Assert.Equal(AiEstimatorOptions.HeuristicLocal, result.Provider);
        Assert.Equal(0, factory.Calls);
    }

    [Fact]
    public async Task Cache_MakesPreviewEqualCreation_PerUser()
    {
        var factory = Respond(Wrap(ValidModelJson));
        var estimator = Resilient(factory);

        await estimator.EstimateAsync("u", Raport(), CancellationToken.None);
        await estimator.EstimateAsync("u", new TaskEstimationRequest("  Przygotować raport kwartalny ", null, false), CancellationToken.None);
        Assert.Equal(1, factory.Calls);

        await estimator.EstimateAsync("u", Raport(true), CancellationToken.None);
        await estimator.EstimateAsync("inny", Raport(), CancellationToken.None);
        Assert.Equal(3, factory.Calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task BlankTitle_IsRejected(string title)
    {
        var ex = await Assert.ThrowsAsync<FocusDomainException>(() =>
            Resilient(Respond("{}")).EstimateAsync("u", new TaskEstimationRequest(title, null, false), CancellationToken.None));
        Assert.Equal(ErrorCodes.ValidationFailed, ex.ErrorCode);
    }

    [Fact]
    public async Task EstimateEndpoint_ReturnsResult_And_AiProjectCanBeCreatedFromIt()
    {
        using var host = new FunctionTestHost();
        var estimator = Resilient(Respond("{}"), AiEstimatorOptions.HeuristicLocal);
        var function = new EstimateFunction(host.Users, estimator);

        var estimate = FunctionTestHost.Read<TaskEstimationResult>(await function.Run(
            FunctionTestHost.Request("""{"title":"Przygotować raport kwartalny","splitIntoSubtasks":true}"""),
            CancellationToken.None));

        Assert.InRange(estimate.SuggestedSubtasks!.Count, 3, 6);

        var subtasks = string.Join(',', estimate.SuggestedSubtasks.Select(s => $$"""{"title":"{{s.Title}}","estimatedMinutes":{{s.EstimatedMinutes}}}"""));
        var tasks = new TaskFunctions(host.Users, host.Workspace, estimator);
        var created = FunctionTestHost.Read<ActionResponse>(await tasks.Create(
            FunctionTestHost.Request($$"""{"title":"Raport","allocationMode":"AiEstimated","subtasks":[{{subtasks}}]}"""),
            CancellationToken.None), 201);

        var project = Assert.Single(created.State.Tasks);
        Assert.True(project.IsProject);
        Assert.Equal(estimate.SuggestedSubtasks.Sum(s => s.PointsReward), project.PointsReward);
    }
}
