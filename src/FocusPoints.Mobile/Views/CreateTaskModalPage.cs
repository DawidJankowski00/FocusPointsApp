using System.Collections.Specialized;
using System.Globalization;
using FocusPoints.Mobile.Core.ViewModels;
using FocusPoints.Mobile.Views.Components;
using FocusPoints.Shared;
using FocusPoints.Shared.Models;

namespace FocusPoints.Mobile.Views;

/// <summary>Osobny ekran z przewijaniem: formularz musi być wygodny przy otwartej klawiaturze.</summary>
public sealed class CreateTaskModalPage : ContentPage
{
    private readonly CreateTaskViewModel _viewModel;
    private readonly Entry _title = UiTheme.Entry("Tytuł");
    private readonly Editor _description = new() { Placeholder = "Opis (opcjonalnie)", TextColor = UiTheme.Text, PlaceholderColor = UiTheme.MutedText, BackgroundColor = UiTheme.Background, HeightRequest = 80 };
    private readonly Button _manual = UiTheme.SecondaryButton("Ręcznie");
    private readonly Button _timeBased = UiTheme.SecondaryButton("Według czasu");
    private readonly Button _ai = UiTheme.SecondaryButton("✨ AI");
    private readonly Entry _points = UiTheme.Entry("Nagroda (pkt)", Keyboard.Numeric);
    private readonly VerticalStackLayout _timeSection = UiTheme.Stack(4);
    private readonly Slider _minutes = new(FocusConstants.TimeBasedMinutesMin, FocusConstants.TimeBasedMinutesMax, 30);
    private readonly Label _timePreview = UiTheme.Body();
    private readonly VerticalStackLayout _aiSection = UiTheme.Stack();
    private readonly Switch _split = new();
    private readonly Label _estimate = UiTheme.Body();
    private readonly VerticalStackLayout _subtasks = UiTheme.Stack(6);
    private readonly Label _subtasksSummary = UiTheme.Body();
    private readonly Switch _recurring = new();
    private readonly Switch _hasDue = new();
    private readonly DatePicker _due = new() { TextColor = UiTheme.Text, Date = DateTime.Today };
    private readonly HorizontalStackLayout _dueRow = new() { Spacing = 8 };
    private readonly Switch _penalty = new();
    private readonly Entry _penaltyPoints = UiTheme.Entry("Kara (pkt)", Keyboard.Numeric);
    private readonly Label _error = UiTheme.Body(null, UiTheme.DebtText);
    private readonly Button _save = UiTheme.PrimaryButton("Utwórz zadanie");

    public CreateTaskModalPage(CreateTaskViewModel viewModel)
    {
        _viewModel = viewModel;
        viewModel.Reset();

        _title.MaxLength = FocusConstants.TitleMaxLength;
        _title.TextChanged += (_, e) => viewModel.Title = e.NewTextValue ?? string.Empty;
        _description.MaxLength = FocusConstants.DescriptionMaxLength;
        _description.TextChanged += (_, e) => viewModel.Description = e.NewTextValue ?? string.Empty;

        _manual.Clicked += (_, _) => viewModel.Mode = PointsAllocationMode.Manual;
        _timeBased.Clicked += (_, _) => viewModel.Mode = PointsAllocationMode.TimeBased;
        _ai.Clicked += (_, _) => viewModel.Mode = PointsAllocationMode.AiEstimated;
        _points.Text = "10";
        _points.TextChanged += (_, e) => viewModel.ManualPoints = ParseInt(e.NewTextValue);
        _minutes.ValueChanged += (_, e) => viewModel.Minutes = (int)(Math.Round(e.NewValue / 5) * 5);
        _timeSection.Add(_minutes);
        _timeSection.Add(_timePreview);

        var estimateButton = UiTheme.SecondaryButton("✨ Wyceń z AI");
        estimateButton.Command = viewModel.EstimateCommand;
        _split.Toggled += (_, e) => viewModel.SplitIntoSubtasks = e.Value;
        _aiSection.Add(Row(_split, "Rozbij projekt na podzadania (3–6 kroków)"));
        _aiSection.Add(estimateButton);
        _aiSection.Add(_estimate);

        var addSubtask = UiTheme.SecondaryButton("+ Dodaj podzadanie");
        addSubtask.Clicked += (_, _) => viewModel.AddSubtask();
        viewModel.DraftSubtasks.CollectionChanged += OnSubtasksChanged;

        _recurring.Toggled += (_, e) => viewModel.IsRecurringDaily = e.Value;
        _hasDue.Toggled += (_, _) => ApplyDueDate();
        _due.DateSelected += (_, _) => ApplyDueDate();
        _dueRow.Add(_hasDue);
        _dueRow.Add(new Label { Text = "Termin", TextColor = UiTheme.Text, VerticalOptions = LayoutOptions.Center });
        _dueRow.Add(_due);

        _penalty.Toggled += (_, e) => viewModel.IsPenaltyEnabled = e.Value;
        _penaltyPoints.TextChanged += (_, e) => viewModel.PenaltyPoints = ParseInt(e.NewTextValue);

        _save.Command = viewModel.SaveCommand;
        var cancel = UiTheme.SecondaryButton("Anuluj");
        cancel.Command = viewModel.CancelCommand;

        var modes = new HorizontalStackLayout { Spacing = 6 };
        modes.Add(_manual);
        modes.Add(_timeBased);
        modes.Add(_ai);

        var stack = UiTheme.Stack(12);
        stack.Padding = new Thickness(16, 32);
        stack.Add(UiTheme.Title("Nowe zadanie"));
        stack.Add(_title);
        stack.Add(_description);
        stack.Add(UiTheme.Heading("Punkty"));
        stack.Add(modes);
        stack.Add(_points);
        stack.Add(_timeSection);
        stack.Add(_aiSection);
        stack.Add(UiTheme.Heading("Podzadania"));
        stack.Add(_subtasks);
        stack.Add(addSubtask);
        stack.Add(_subtasksSummary);
        stack.Add(Row(_recurring, "🔁 Zadanie codzienne (nawyki)"));
        stack.Add(_dueRow);
        stack.Add(Row(_penalty, "💀 Kara za niewykonanie na czas"));
        stack.Add(_penaltyPoints);
        stack.Add(_error);
        stack.Add(_save);
        stack.Add(cancel);
        UiTheme.Style(this, new ScrollView { Content = stack });

        viewModel.PropertyChanged += (_, _) => Dispatcher.Dispatch(Render);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.Reset();
        _title.Text = string.Empty;
        _description.Text = string.Empty;
        _points.Text = "10";
        _minutes.Value = 30;
        _split.IsToggled = false;
        _recurring.IsToggled = false;
        _hasDue.IsToggled = false;
        _penalty.IsToggled = false;
        _penaltyPoints.Text = string.Empty;
        Render();
    }

    private static int? ParseInt(string? text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static HorizontalStackLayout Row(Switch toggle, string text)
    {
        var row = new HorizontalStackLayout { Spacing = 8 };
        row.Add(toggle);
        row.Add(new Label { Text = text, TextColor = UiTheme.Text, VerticalOptions = LayoutOptions.Center });
        return row;
    }

    private void ApplyDueDate() => _viewModel.DueDateLocal = _hasDue.IsToggled && _due.Date is { } date ? DateOnly.FromDateTime(date) : null;

    private void OnSubtasksChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        _subtasks.Clear();
        foreach (var draft in _viewModel.DraftSubtasks)
        {
            _subtasks.Add(CreateSubtaskRow(draft));
        }

        Render();
    }

    private Border CreateSubtaskRow(DraftSubtask draft)
    {
        var title = UiTheme.Entry("Tytuł podzadania");
        title.Text = draft.Title;
        title.TextChanged += (_, e) => draft.Title = e.NewTextValue ?? string.Empty;

        var value = UiTheme.Entry("Wartość", Keyboard.Numeric);
        value.WidthRequest = 90;
        value.Text = draft.Value?.ToString(CultureInfo.InvariantCulture);
        value.TextChanged += (_, e) =>
        {
            draft.Value = ParseInt(e.NewTextValue);
            Render();
        };

        var unit = UiTheme.SecondaryButton(draft.Unit == SubtaskUnit.Points ? "pkt" : "min");
        unit.Clicked += (_, _) =>
        {
            draft.Unit = draft.Unit == SubtaskUnit.Points ? SubtaskUnit.Minutes : SubtaskUnit.Points;
            unit.Text = draft.Unit == SubtaskUnit.Points ? "pkt" : "min";
            Render();
        };

        var remove = UiTheme.SecondaryButton("✕");
        remove.Clicked += (_, _) => _viewModel.RemoveSubtask(draft);

        var controls = new HorizontalStackLayout { Spacing = 6 };
        controls.Add(value);
        controls.Add(unit);
        controls.Add(remove);

        var column = UiTheme.Stack(6);
        column.Add(title);
        column.Add(controls);
        return UiTheme.Card(column);
    }

    private void Render()
    {
        var vm = _viewModel;
        var hasSubtasks = vm.DraftSubtasks.Count > 0;

        _manual.BackgroundColor = vm.Mode == PointsAllocationMode.Manual ? UiTheme.Accent : UiTheme.Border;
        _timeBased.BackgroundColor = vm.Mode == PointsAllocationMode.TimeBased ? UiTheme.Accent : UiTheme.Border;
        _ai.BackgroundColor = vm.Mode == PointsAllocationMode.AiEstimated ? UiTheme.Accent : UiTheme.Border;

        _points.IsVisible = vm.Mode == PointsAllocationMode.Manual && !hasSubtasks;
        _timeSection.IsVisible = vm.Mode == PointsAllocationMode.TimeBased && !hasSubtasks;
        _timePreview.Text = $"{vm.Minutes} min pracy → {vm.TimeBasedPreview} pkt ({vm.TimeBasedPreview / FocusConstants.PointsPerMinute} min w sklepie)";
        _aiSection.IsVisible = vm.Mode == PointsAllocationMode.AiEstimated;
        _estimate.IsVisible = vm.Estimate is not null;
        if (vm.Estimate is { } estimate)
        {
            _estimate.Text = $"{estimate.SuggestedPoints} pkt • {estimate.EstimatedMinutes} min • {estimate.Difficulty} • {estimate.Provider}\n{estimate.Justification}";
        }

        _subtasksSummary.IsVisible = hasSubtasks;
        _subtasksSummary.Text = $"Suma: {vm.RewardPreview} pkt, premia końcowa: +{vm.BonusPreview} pkt";
        _dueRow.IsVisible = !vm.IsRecurringDaily;
        _penaltyPoints.IsVisible = vm.IsPenaltyEnabled;
        _penaltyPoints.Placeholder = $"Kara (domyślnie {vm.PenaltyPreview} pkt)";
        _error.Text = vm.ErrorMessage;
        _error.IsVisible = !string.IsNullOrEmpty(vm.ErrorMessage);
        _save.IsEnabled = !vm.IsBusy;
    }
}
