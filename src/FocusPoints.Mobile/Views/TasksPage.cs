using FocusPoints.Mobile.Core.ViewModels;
using FocusPoints.Mobile.Views.Components;
using FocusPoints.Shared.Models;

namespace FocusPoints.Mobile.Views;

public sealed class TasksPage : ContentPage
{
    private readonly TasksViewModel _viewModel;
    private readonly StatusBanners _banners;
    private readonly Label _points = new() { FontSize = 34, FontAttributes = FontAttributes.Bold };
    private readonly Label _bank = UiTheme.Muted();
    private readonly Label _debt = UiTheme.Body("💀 Aktywny Dług Punktowy! Odpracuj ujemne punkty zadaniami, aby odblokować sklep.", UiTheme.DebtText);
    private readonly Label _message = UiTheme.Body(null, Color.FromArgb("#6EE7B7"));
    private readonly Label _error = UiTheme.Body(null, UiTheme.DebtText);
    private readonly Button _open = UiTheme.SecondaryButton("Do zrobienia");
    private readonly Button _done = UiTheme.SecondaryButton("Ukończone");
    private readonly Button _all = UiTheme.SecondaryButton("Wszystkie");
    private readonly VerticalStackLayout _list = UiTheme.Stack();
    private readonly RefreshView _refresh = new();

    public TasksPage(TasksViewModel viewModel, StatusBanners banners)
    {
        _viewModel = viewModel;
        _banners = banners;

        _open.Clicked += (_, _) => viewModel.Filter = TaskFilter.Open;
        _done.Clicked += (_, _) => viewModel.Filter = TaskFilter.Done;
        _all.Clicked += (_, _) => viewModel.Filter = TaskFilter.All;

        var add = UiTheme.PrimaryButton("+ Dodaj zadanie / projekt");
        add.Command = viewModel.OpenCreateCommand;

        var filters = new HorizontalStackLayout { Spacing = 6 };
        filters.Add(_open);
        filters.Add(_done);
        filters.Add(_all);

        var stack = UiTheme.Stack(12);
        stack.Padding = 16;
        stack.Add(banners);
        stack.Add(_points);
        stack.Add(_bank);
        stack.Add(_debt);
        stack.Add(_message);
        stack.Add(_error);
        stack.Add(add);
        stack.Add(filters);
        stack.Add(_list);

        _refresh.Command = new Command(async () =>
        {
            await viewModel.RefreshCommand.ExecuteAsync(null);
            _refresh.IsRefreshing = false;
        });
        _refresh.Content = new ScrollView { Content = stack };
        UiTheme.Style(this, _refresh, "Zadania");

        viewModel.PropertyChanged += (_, _) => Dispatcher.Dispatch(Render);
        Render();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _banners.Refresh();
    }

    private void Render()
    {
        var vm = _viewModel;
        _points.Text = $"{vm.CurrentPoints} pkt";
        _points.TextColor = vm.HasPointDebt ? UiTheme.DebtText : UiTheme.AccentText;
        _bank.Text = $"🏦 Bank weekendowy: {vm.WeekendBankPoints} pkt";
        _bank.IsVisible = vm.IsWeekendBankVisible;
        _debt.IsVisible = vm.HasPointDebt;
        _message.Text = vm.StatusMessage;
        _message.IsVisible = !string.IsNullOrEmpty(vm.StatusMessage);
        _error.Text = vm.ErrorMessage;
        _error.IsVisible = !string.IsNullOrEmpty(vm.ErrorMessage);

        _open.BackgroundColor = vm.Filter == TaskFilter.Open ? UiTheme.Accent : UiTheme.Border;
        _done.BackgroundColor = vm.Filter == TaskFilter.Done ? UiTheme.Accent : UiTheme.Border;
        _all.BackgroundColor = vm.Filter == TaskFilter.All ? UiTheme.Accent : UiTheme.Border;

        _list.Clear();
        if (!vm.HasState)
        {
            _list.Add(UiTheme.Muted("Zaloguj się w zakładce Ustawienia, aby zobaczyć zadania."));
        }
        else if (vm.Tasks.Count == 0)
        {
            _list.Add(UiTheme.Muted("Brak zadań w tym widoku."));
        }

        foreach (var task in vm.Tasks)
        {
            _list.Add(CreateCard(task));
        }
    }

    private Border CreateCard(TaskItem task)
    {
        var column = UiTheme.Stack(6);
        column.Add(UiTheme.Heading(task.Title));

        if (!string.IsNullOrEmpty(task.Description))
        {
            column.Add(UiTheme.Muted(task.Description));
        }

        column.Add(UiTheme.Body(DescribeBadges(task), UiTheme.AccentText));

        if (task.DueDateLocal is { } due)
        {
            var overdue = !task.IsDone && due < _viewModel.LocalDate;
            column.Add(UiTheme.Body($"Termin: {due:yyyy-MM-dd}", overdue ? UiTheme.DebtText : UiTheme.MutedText));
        }

        if (task.IsProject)
        {
            AddChecklist(column, task);
        }
        else if (!task.IsDone)
        {
            var complete = UiTheme.SuccessButton($"✓ Ukończ (+{task.PointsReward} pkt)");
            complete.Clicked += (_, _) => _ = _viewModel.CompleteTaskAsync(task);
            column.Add(complete);
        }

        var delete = UiTheme.SecondaryButton("Usuń");
        delete.Clicked += (_, _) => _ = _viewModel.DeleteTaskAsync(task);
        column.Add(delete);

        return UiTheme.Card(column);
    }

    private void AddChecklist(VerticalStackLayout column, TaskItem task)
    {
        var done = task.Subtasks.Count(subtask => subtask.IsCompleted);
        column.Add(new ProgressBar { Progress = task.Subtasks.Count == 0 ? 0 : (double)done / task.Subtasks.Count, ProgressColor = UiTheme.Success });
        column.Add(UiTheme.Muted($"{done}/{task.Subtasks.Count} ukończone • +{task.CompletionBonusPoints} pkt premii na końcu"));

        foreach (var subtask in task.Subtasks)
        {
            if (subtask.IsCompleted)
            {
                column.Add(UiTheme.Body($"✓ {subtask.Title}", UiTheme.MutedText));
            }
            else
            {
                var button = UiTheme.SecondaryButton($"{subtask.Title} (+{subtask.PointsReward})");
                button.Clicked += (_, _) => _ = _viewModel.CompleteSubtaskAsync(task, subtask);
                column.Add(button);
            }
        }
    }

    private static string DescribeBadges(TaskItem task)
    {
        var mode = task.AllocationMode switch
        {
            PointsAllocationMode.Manual => "✍️ Ręcznie",
            PointsAllocationMode.TimeBased => "⏱️ Czasowe",
            _ => $"✨ AI{(task.DifficultyLevel is { } level ? $" {level}" : string.Empty)}",
        };

        var parts = new List<string> { mode, $"+{task.PointsReward} pkt" };
        if (task.IsRecurringDaily)
        {
            parts.Add("🔁 Codzienne");
        }

        if (task.IsPenaltyEnabled)
        {
            parts.Add($"💀 Kara -{task.PenaltyPoints} pkt");
        }

        return string.Join(" • ", parts);
    }
}
