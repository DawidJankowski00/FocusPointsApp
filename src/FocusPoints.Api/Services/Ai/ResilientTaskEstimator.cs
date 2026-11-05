using System.Security.Cryptography;
using System.Text;
using FocusPoints.Api.Configuration;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Services;
using FocusPoints.Shared.Validation;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FocusPoints.Api.Services.Ai;

/// <summary>
/// Wybiera dostawcę z konfiguracji. Każdy błąd modelu kończy się wyceną heurystyczną, bo aplikacja
/// nie może przestać działać przez AI. Cache sprawia, że podgląd wyceny równa się wartości przy tworzeniu zadania.
/// </summary>
public sealed partial class ResilientTaskEstimator(
    IOptions<AiEstimatorOptions> options,
    OpenAiCompatibleTaskEstimator openAi,
    IMemoryCache cache,
    ILogger<ResilientTaskEstimator> logger) : ITaskPointsEstimator
{
    public const string FallbackProvider = AiEstimatorOptions.HeuristicLocal + " (fallback)";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(15);

    public async Task<TaskEstimationResult> EstimateAsync(string userId, TaskEstimationRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var normalized = request with
        {
            Title = TaskValidator.NormalizeTitle(request.Title),
            Description = TaskValidator.NormalizeDescription(request.Description),
        };

        var key = CacheKey(userId, normalized);
        if (cache.TryGetValue<TaskEstimationResult>(key, out var cached) && cached is not null)
        {
            return cached;
        }

        var result = await EstimateWithFallbackAsync(userId, normalized, ct).ConfigureAwait(false);
        cache.Set(key, result, CacheDuration);
        return result;
    }

    private async Task<TaskEstimationResult> EstimateWithFallbackAsync(string userId, TaskEstimationRequest request, CancellationToken ct)
    {
        if (options.Value.Provider != AiEstimatorOptions.OpenAiCompatible)
        {
            return HeuristicLocalTaskEstimator.Estimate(request);
        }

        try
        {
            return await openAi.EstimateAsync(userId, request, ct).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Dowolny błąd dostawcy oznacza fallback; przerwanie przez klienta przechodzi dalej.
        catch (Exception exception) when (!ct.IsCancellationRequested)
#pragma warning restore CA1031
        {
            LogFallback(logger, exception.GetType().Name);
            return HeuristicLocalTaskEstimator.Estimate(request) with { Provider = FallbackProvider };
        }
    }

    private static string CacheKey(string userId, TaskEstimationRequest request)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{request.Title}\0{request.Description}\0{request.SplitIntoSubtasks}"));
        return $"estimate:{userId}:{Convert.ToHexString(hash)}";
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Wycena modelu AI nie powiodła się ({ErrorType}); używam HeuristicLocal.")]
    private static partial void LogFallback(ILogger logger, string errorType);
}
