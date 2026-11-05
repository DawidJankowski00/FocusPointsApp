using System.Globalization;
using System.Text;
using FocusPoints.Api.Configuration;
using FocusPoints.Shared;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Services;

namespace FocusPoints.Api.Services.Ai;

/// <summary>Deterministyczna wycena offline: działa bez kluczy API i jest fallbackiem dla modeli LLM.</summary>
public sealed class HeuristicLocalTaskEstimator : ITaskPointsEstimator
{
    private const int BaseMinutes = 15;
    private const int MinutesPerWord = 2;
    private const int BaseMinutesMax = 240;

    private static readonly (double Multiplier, string Category, string[] Stems)[] KeywordGroups =
    [
        (2.5, "Zadanie analityczne", ["kodowa", "raport", "prezentacj", "projekt", "egzamin"]),
        (1.5, "Zadanie rozwojowe", ["trening", "nauk", "czyta"]),
        (1.0, "Zadanie domowe", ["sprzata", "zakup", "pranie"]),
        (0.5, "Szybkie zadanie", ["szybki", "krotki", "mail", "telefon"]),
    ];

    public Task<TaskEstimationResult> EstimateAsync(string userId, TaskEstimationRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Task.FromResult(Estimate(request));
    }

    public static TaskEstimationResult Estimate(TaskEstimationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var words = Normalize($"{request.Title} {request.Description}")
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        var baseMinutes = Math.Clamp(BaseMinutes + (words.Length * MinutesPerWord), FocusConstants.TimeBasedMinutesMin, BaseMinutesMax);

        var (multiplier, category, stems) = KeywordGroups.FirstOrDefault(g => g.Stems.Any(s => words.Any(w => w.StartsWith(s, StringComparison.Ordinal))));
        var minutes = Math.Clamp(
            (int)Math.Round(baseMinutes * (multiplier == 0 ? 1.0 : multiplier), MidpointRounding.AwayFromZero),
            FocusConstants.TimeBasedMinutesMin,
            FocusConstants.TimeBasedMinutesMax);

        var points = PointsCalculator.NormalizeAiPoints(PointsCalculator.CalculateTimeBasedPoints(minutes));
        var matched = stems is null ? [] : words.Where(w => stems.Any(s => w.StartsWith(s, StringComparison.Ordinal))).Distinct().ToList();
        var justification = matched.Count > 0
            ? $"{category} (~{minutes} min) – wykryto słowa: {string.Join(", ", matched)}."
            : $"Zadanie (~{minutes} min) – wycena na podstawie długości opisu.";

        return new TaskEstimationResult(
            points,
            minutes,
            DifficultyFor(minutes),
            justification,
            request.SplitIntoSubtasks ? Split(minutes) : null,
            AiEstimatorOptions.HeuristicLocal);
    }

    public static TaskDifficulty DifficultyFor(int minutes) => minutes switch
    {
        <= 10 => TaskDifficulty.Trivial,
        <= 30 => TaskDifficulty.Easy,
        <= 60 => TaskDifficulty.Medium,
        <= 150 => TaskDifficulty.Hard,
        _ => TaskDifficulty.Epic,
    };

    /// <summary>Przygotowanie → Realizacja 1..n → Weryfikacja; dłuższa praca to więcej kroków (3–6).</summary>
    private static List<SuggestedSubTask> Split(int minutes)
    {
        var steps = Math.Clamp(3 + (minutes / 120), FocusConstants.AiSubtasksMin, FocusConstants.AiSubtasksMax);
        var realizationSteps = steps - 2;
        var edgeMinutes = minutes / 5;
        var realizationMinutes = (minutes - (2 * edgeMinutes)) / realizationSteps;

        var subtasks = new List<SuggestedSubTask> { NewStep("Przygotowanie", edgeMinutes) };
        for (var i = 1; i <= realizationSteps; i++)
        {
            subtasks.Add(NewStep(realizationSteps == 1 ? "Realizacja" : $"Realizacja {i}", realizationMinutes));
        }

        subtasks.Add(NewStep("Weryfikacja", edgeMinutes));
        return subtasks;
    }

    private static SuggestedSubTask NewStep(string title, int minutes)
    {
        var clamped = Math.Clamp(minutes, FocusConstants.SubtaskMinutesMin, FocusConstants.SubtaskMinutesMax);
        return new SuggestedSubTask(title, clamped, PointsCalculator.CalculateTimeBasedPoints(clamped));
    }

    /// <summary>Małe litery bez polskich znaków, tak aby „Sprzątanie” i „sprzatanie” znaczyły to samo.</summary>
    private static string Normalize(string text)
    {
#pragma warning disable CA1308 // Porównujemy z rdzeniami zapisanymi małymi literami.
        var decomposed = text.ToLowerInvariant().Replace('ł', 'l').Normalize(NormalizationForm.FormD);
#pragma warning restore CA1308

        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.IsLetterOrDigit(character) ? character : ' ');
            }
        }

        return builder.ToString();
    }
}
