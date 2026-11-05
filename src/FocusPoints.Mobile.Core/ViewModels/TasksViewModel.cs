using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FocusPoints.Mobile.Core.Services;
using FocusPoints.Shared.Models;

namespace FocusPoints.Mobile.Core.ViewModels;

public enum TaskFilter
{
    Open,
    Done,
    All,
}

public sealed partial class TasksViewModel : ViewModelBase, IDisposable
{
    private readonly FocusMobileApiClient _api;
    private readonly InMemoryBlockState _blockState;
    private readonly SyncCoordinator _sync;
    private readonly INavigationService _navigation;
    private readonly IMainThreadDispatcher _dispatcher;

    [ObservableProperty]
    private int _currentPoints;

    [ObservableProperty]
    private int _weekendBankPoints;

    [ObservableProperty]
    private bool _isWeekendBankVisible;

    [ObservableProperty]
    private bool _hasPointDebt;

    [ObservableProperty]
    private TaskFilter _filter;

    [ObservableProperty]
    private IReadOnlyList<TaskItem> _tasks = [];

    [ObservableProperty]
    private bool _hasState;

    [ObservableProperty]
    private DateOnly _localDate;

    public TasksViewModel(
        FocusMobileApiClient api,
        InMemoryBlockState blockState,
        SyncCoordinator sync,
        INavigationService navigation,
        IMainThreadDispatcher dispatcher)
    {
        _api = api;
        _blockState = blockState;
        _sync = sync;
        _navigation = navigation;
        _dispatcher = dispatcher;
        _blockState.StateChanged += OnStateChanged;
        ApplyState();
    }

    [RelayCommand]
    private Task RefreshAsync() => _sync.RefreshNowAsync();

    [RelayCommand]
    private Task OpenCreateAsync() => _navigation.ShowCreateTaskAsync();

    public Task CompleteTaskAsync(TaskItem task)
    {
        ArgumentNullException.ThrowIfNull(task);
        return RunAsync(async () => StatusMessage = (await _api.CompleteTaskAsync(task.Id)).Message);
    }

    public Task CompleteSubtaskAsync(TaskItem task, SubTaskItem subtask)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(subtask);
        return RunAsync(async () => StatusMessage = (await _api.CompleteSubtaskAsync(task.Id, subtask.Id)).Message);
    }

    public async Task DeleteTaskAsync(TaskItem task)
    {
        ArgumentNullException.ThrowIfNull(task);

        if (await _navigation.ConfirmAsync("Usunąć zadanie?", $"„{task.Title}” zniknie bez zwrotu punktów i bez kary.", "Usuń"))
        {
            await RunAsync(async () => StatusMessage = (await _api.DeleteTaskAsync(task.Id)).Message);
        }
    }

    public void Dispose() => _blockState.StateChanged -= OnStateChanged;

    partial void OnFilterChanged(TaskFilter value) => ApplyState();

    private void OnStateChanged(object? sender, EventArgs e) => _dispatcher.Post(ApplyState);

    private void ApplyState()
    {
        var state = _blockState.LatestState;
        HasState = state is not null;
        CurrentPoints = state?.Profile.CurrentPoints ?? 0;
        WeekendBankPoints = state?.Profile.WeekendBankPoints ?? 0;
        IsWeekendBankVisible = state?.Profile.RolloverMode == RolloverMode.WeekendHalfBank;
        HasPointDebt = state?.HasPointDebt ?? false;
        LocalDate = state?.LocalDate ?? default;
        Tasks = (state?.Tasks ?? [])
            .Where(task => Filter == TaskFilter.All || task.IsDone == (Filter == TaskFilter.Done))
            .ToList();
    }
}
