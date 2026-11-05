using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using FocusPoints.Api.Configuration;
using FocusPoints.Shared;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Services;
using Microsoft.Extensions.Options;

namespace FocusPoints.Api.Services.Ai;

/// <summary>Wycena przez API zgodne z OpenAI (Gemini, Groq, Ollama, Azure OpenAI). Każdy błąd obsługuje ResilientTaskEstimator.</summary>
public sealed class OpenAiCompatibleTaskEstimator : ITaskPointsEstimator
{
    public const string HttpClientName = "AiEstimator";
    private const int MaxJustificationLength = 500;

    private const string SystemPrompt = """
        Wyceniasz zadania użytkownika aplikacji produktywności. Odpowiadasz wyłącznie czystym JSON-em:
        {"points": liczba, "minutes": liczba, "difficulty": "Trivial|Easy|Medium|Hard|Epic", "justification": "krótkie uzasadnienie po polsku", "subtasks": [{"title": "tytuł po polsku", "minutes": liczba}]}
        Zasady: 2 punkty to 1 minuta nagrody. Zadania proste (5-15 min) = 4-10 pkt, średnie (30-60 min) = 20-40 pkt, trudne i projekty (90-180 min) = 60-120 pkt. Punkty są parzyste, w zakresie 2-120.
        Pole "subtasks" wypełniasz tylko na prośbę: 3-6 dopasowanych kroków, każdy po 5-182 minuty. W przeciwnym razie zwracasz pustą tablicę.
        """;

    private readonly IHttpClientFactory _httpClients;
    private readonly IOptions<AiEstimatorOptions> _options;
    private readonly TimeSpan _timeout;

    public OpenAiCompatibleTaskEstimator(IHttpClientFactory httpClients, IOptions<AiEstimatorOptions> options)
        : this(httpClients, options, TimeSpan.FromSeconds(5))
    {
    }

    internal OpenAiCompatibleTaskEstimator(IHttpClientFactory httpClients, IOptions<AiEstimatorOptions> options, TimeSpan timeout)
    {
        _httpClients = httpClients;
        _options = options;
        _timeout = timeout;
    }

    public async Task<TaskEstimationResult> EstimateAsync(string userId, TaskEstimationRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var options = _options.Value;
        var endpoint = options.Endpoint ?? throw new InvalidOperationException("Brak AiEstimator:Endpoint.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_timeout);

        using var message = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(BuildPayload(request, options.Model).ToJsonString(), Encoding.UTF8, "application/json"),
        };
        if (!string.IsNullOrEmpty(options.ApiKey))
        {
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        }

        using var client = _httpClients.CreateClient(HttpClientName);
        using var response = await client.SendAsync(message, timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
        return ParseResponse(body, request.SplitIntoSubtasks);
    }

    private static JsonObject BuildPayload(TaskEstimationRequest request, string? model)
    {
        var split = request.SplitIntoSubtasks ? "Rozbij zadanie na podzadania." : "Nie rozbijaj zadania na podzadania.";
        var prompt = $"Tytuł: {request.Title}\nOpis: {request.Description ?? "(brak)"}\n{split}";

        return new JsonObject
        {
            ["model"] = model,
            ["temperature"] = 0,
            ["response_format"] = new JsonObject { ["type"] = "json_object" },
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = SystemPrompt },
                new JsonObject { ["role"] = "user", ["content"] = prompt }),
        };
    }

    private static TaskEstimationResult ParseResponse(string body, bool split)
    {
        var content = JsonNode.Parse(body)?["choices"]?[0]?["message"]?["content"]?.GetValue<string>()
            ?? throw new FormatException("Brak treści odpowiedzi modelu.");

        var estimate = JsonNode.Parse(StripCodeFence(content)) ?? throw new FormatException("Pusta odpowiedź modelu.");

        var minutes = Math.Clamp(
            estimate["minutes"]?.GetValue<int>() ?? throw new FormatException("Brak pola minutes."),
            FocusConstants.TimeBasedMinutesMin,
            FocusConstants.TimeBasedMinutesMax);
        var points = PointsCalculator.NormalizeAiPoints(estimate["points"]?.GetValue<int>() ?? throw new FormatException("Brak pola points."));

        var justification = estimate["justification"]?.GetValue<string>()?.Trim();
        if (string.IsNullOrEmpty(justification))
        {
            throw new FormatException("Brak pola justification.");
        }

        var difficulty = Enum.TryParse<TaskDifficulty>(estimate["difficulty"]?.GetValue<string>(), ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : HeuristicLocalTaskEstimator.DifficultyFor(minutes);

        return new TaskEstimationResult(
            points,
            minutes,
            difficulty,
            justification.Length > MaxJustificationLength ? justification[..MaxJustificationLength] : justification,
            split ? ParseSubtasks(estimate["subtasks"]?.AsArray()) : null,
            AiEstimatorOptions.OpenAiCompatible);
    }

    private static List<SuggestedSubTask> ParseSubtasks(JsonArray? subtasks)
    {
        var parsed = new List<SuggestedSubTask>();
        foreach (var subtask in subtasks ?? [])
        {
            var title = subtask?["title"]?.GetValue<string>()?.Trim();
            if (string.IsNullOrEmpty(title))
            {
                continue;
            }

            var minutes = Math.Clamp(
                subtask?["minutes"]?.GetValue<int>() ?? FocusConstants.SubtaskMinutesMin,
                FocusConstants.SubtaskMinutesMin,
                FocusConstants.SubtaskMinutesMax);
            var trimmedTitle = title.Length > FocusConstants.TitleMaxLength ? title[..FocusConstants.TitleMaxLength] : title;
            parsed.Add(new SuggestedSubTask(trimmedTitle, minutes, PointsCalculator.CalculateTimeBasedPoints(minutes)));
        }

        return parsed.Count >= FocusConstants.AiSubtasksMin
            ? parsed.Take(FocusConstants.AiSubtasksMax).ToList()
            : throw new FormatException("Model zwrócił za mało podzadań.");
    }

    /// <summary>Część modeli owija JSON w blok ```json mimo response_format.</summary>
    private static string StripCodeFence(string content)
    {
        var start = content.IndexOf('{', StringComparison.Ordinal);
        var end = content.LastIndexOf('}');
        return start >= 0 && end > start ? content[start..(end + 1)] : content;
    }
}
