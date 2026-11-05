using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FocusPoints.Mobile.Core.Services;
using FocusPoints.Shared;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Services;

namespace FocusPoints.Mobile.Core.ViewModels;

public enum SubtaskUnit
{
    Points,
    Minutes,
}

public sealed partial class DraftSubtask : ObservableObject
{
    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private SubtaskUnit _unit = SubtaskUnit.Points;

    [ObservableProperty]
    private int? _value = 10;

    public int PreviewPoints => Value switch
    {
        null => 0,
        _ when Unit == SubtaskUnit.Points => Value.Value,
        >= FocusConstants.TimeBasedMinutesMin and <= FocusConstants.TimeBasedMinutesMax => PointsCalculator.CalculateTimeBasedPoints(Value.Value),
        _ => 0,
    };
}

public sealed partial class CreateTaskViewModel(FocusMobileApiClient api, INavigationService navigation) : ViewModelBase
{
    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private PointsAllocationMode _mode;

    [ObservableProperty]
    private int? _manualPoints = 10;

    [ObservableProperty]
    private int _minutes = 30;

    [ObservableProperty]
    private bool _splitIntoSubtasks;

    [ObservableProperty]
    private TaskEstimationResult? _estimate;

    [ObservableProperty]
    private bool _isRecurringDaily;

    [ObservableProperty]
    private DateOnly? _dueDateLocal;

    [ObservableProperty]
    private bool _isPenaltyEnabled;

    [ObservableProperty]
    private int? _penaltyPoints;

    public ObservableCollection<DraftSubtask> DraftSubtasks { get; } = [];

    public int TimeBasedPreview =>
        Minutes is >= FocusConstants.TimeBasedMinutesMin and <= FocusConstants.TimeBasedMinutesMax
            ? PointsCalculator.CalculateTimeBasedPoints(Minutes)
            : 0;

    public int RewardPreview
    {
        get
        {
            if (DraftSubtasks.Count > 0)
            {
                return DraftSubtasks.Sum(subtask => subtask.PreviewPoints);
            }

            return Mode switch
            {
                PointsAllocationMode.Manual => ManualPoints ?? 0,
                PointsAllocationMode.TimeBased => TimeBasedPreview,
                _ => Estimate?.SuggestedPoints ?? 0,
            };
        }
    }

    public int BonusPreview => DraftSubtasks.Count > 0 ? PointsCalculator.CalculateCompletionBonus(RewardPreview) : 0;

    public int PenaltyPreview => PenaltyPoints ?? PointsCalculator.CalculateDefaultPenalty(RewardPreview);

    public void Reset()
    {
        Title = string.Empty;
        Description = string.Empty;
        Mode = PointsAllocationMode.Manual;
        ManualPoints = 10;
        Minutes = 30;
        SplitIntoSubtasks = false;
        Estimate = null;
        IsRecurringDaily = false;
        DueDateLocal = null;
        IsPenaltyEnabled = false;
        PenaltyPoints = null;
        DraftSubtasks.Clear();
        ErrorMessage = null;
    }

    public DraftSubtask AddSubtask()
    {
        var draft = new DraftSubtask();
        DraftSubtasks.Add(draft);
        return draft;
    }

    public void RemoveSubtask(DraftSubtask draft) => DraftSubtasks.Remove(draft);

    [RelayCommand]
    private async Task EstimateAsync()
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            ErrorMessage = "Podaj tytuł, aby wycenić zadanie.";
            return;
        }

        await RunAsync(async () =>
        {
            var result = await api.EstimateTaskAsync(new TaskEstimationRequest(Title.Trim(), NullIfBlank(Description), SplitIntoSubtasks));
            Estimate = result;

            if (SplitIntoSubtasks)
            {
                DraftSubtasks.Clear();
                foreach (var suggested in result.SuggestedSubtasks ?? [])
                {
                    // Podzadania z AI idą jako minuty: punkty liczy serwer.
                    DraftSubtasks.Add(new DraftSubtask { Title = suggested.Title, Unit = SubtaskUnit.Minutes, Value = suggested.EstimatedMinutes });
                }
            }
        });
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var error = Validate();
        if (error is not null)
        {
            ErrorMessage = error;
            return;
        }

        var saved = await RunAsync(() => api.CreateTaskAsync(BuildRequest()));
        if (saved)
        {
            Reset();
            await navigation.CloseModalAsync();
        }
    }

    [RelayCommand]
    private Task CancelAsync() => navigation.CloseModalAsync();

    /// <summary>Te same limity co na serwerze, który i tak sprawdza je ponownie.</summary>
    public string? Validate()
    {
        var title = Title.Trim();
        if (title.Length is 0 or > FocusConstants.TitleMaxLength)
        {
            return $"Tytuł musi mieć od 1 do {FocusConstants.TitleMaxLength} znaków.";
        }

        if (Description.Trim().Length > FocusConstants.DescriptionMaxLength)
        {
            return $"Opis może mieć najwyżej {FocusConstants.DescriptionMaxLength} znaków.";
        }

        if (IsPenaltyEnabled && PenaltyPoints is < FocusConstants.PenaltyPointsMin or > FocusConstants.PenaltyPointsMax)
        {
            return $"Kara musi wynosić od {FocusConstants.PenaltyPointsMin} do {FocusConstants.PenaltyPointsMax} pkt.";
        }

        return DraftSubtasks.Count > 0 ? ValidateSubtasks() : ValidateSingleTask();
    }

    private string? ValidateSingleTask() => Mode switch
    {
        PointsAllocationMode.Manual when ManualPoints is not (>= FocusConstants.ManualPointsMin and <= FocusConstants.ManualPointsMax) =>
            $"Nagroda musi wynosić od {FocusConstants.ManualPointsMin} do {FocusConstants.ManualPointsMax} pkt.",
        PointsAllocationMode.TimeBased when Minutes is < FocusConstants.TimeBasedMinutesMin or > FocusConstants.TimeBasedMinutesMax =>
            $"Czas musi wynosić od {FocusConstants.TimeBasedMinutesMin} do {FocusConstants.TimeBasedMinutesMax} minut.",
        PointsAllocationMode.AiEstimated when Estimate is null => "Najpierw wyceń zadanie.",
        _ => null,
    };

    private string? ValidateSubtasks()
    {
        if (DraftSubtasks.Count > FocusConstants.MaxSubtasksPerProject)
        {
            return $"Projekt może mieć najwyżej {FocusConstants.MaxSubtasksPerProject} podzadań.";
        }

        foreach (var draft in DraftSubtasks)
        {
            var title = draft.Title.Trim();
            if (title.Length is 0 or > FocusConstants.TitleMaxLength)
            {
                return $"Każde podzadanie musi mieć tytuł (do {FocusConstants.TitleMaxLength} znaków).";
            }

            if (draft.Unit == SubtaskUnit.Points && draft.Value is not (>= FocusConstants.SubtaskPointsMin and <= FocusConstants.SubtaskPointsMax))
            {
                return $"„{title}”: punkty muszą wynosić od {FocusConstants.SubtaskPointsMin} do {FocusConstants.SubtaskPointsMax}.";
            }

            if (draft.Unit == SubtaskUnit.Minutes && draft.Value is not (>= FocusConstants.SubtaskMinutesMin and <= FocusConstants.SubtaskMinutesMax))
            {
                return $"„{title}”: czas musi wynosić od {FocusConstants.SubtaskMinutesMin} do {FocusConstants.SubtaskMinutesMax} minut. Dłuższą pracę podziel na kilka podzadań.";
            }
        }

        return null;
    }

    public CreateTaskRequest BuildRequest()
    {
        var hasSubtasks = DraftSubtasks.Count > 0;

        return new CreateTaskRequest(
            Title.Trim(),
            NullIfBlank(Description),
            Mode,
            !hasSubtasks && Mode == PointsAllocationMode.Manual ? ManualPoints : null,
            !hasSubtasks && Mode == PointsAllocationMode.TimeBased ? Minutes : null,
            IsRecurringDaily,
            IsRecurringDaily ? null : DueDateLocal,
            IsPenaltyEnabled,
            IsPenaltyEnabled ? PenaltyPoints : null,
            hasSubtasks
                ? DraftSubtasks.Select(draft => new CreateSubTaskRequest(
                    draft.Title.Trim(),
                    draft.Unit == SubtaskUnit.Points ? draft.Value : null,
                    draft.Unit == SubtaskUnit.Minutes ? draft.Value : null)).ToList()
                : null);
    }

    private static string? NullIfBlank(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    // Wycena dotyczy konkretnego tytułu i opisu.
    partial void OnTitleChanged(string value) => Estimate = null;

    partial void OnDescriptionChanged(string value) => Estimate = null;
}
