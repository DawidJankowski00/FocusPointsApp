using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FocusPoints.Mobile.Core.Services;
using FocusPoints.Shared.Services;

namespace FocusPoints.Mobile.Core.ViewModels;

public sealed partial class LockOverlayViewModel : ViewModelBase, IDisposable
{
    private readonly FocusMobileApiClient _api;
    private readonly InMemoryBlockState _blockState;
    private readonly INavigationService _navigation;
    private readonly IPlatformBlockerService _platform;
    private readonly IMainThreadDispatcher _dispatcher;

    [ObservableProperty]
    private string _blockedAppName = string.Empty;

    [ObservableProperty]
    private string _blockedPackageName = string.Empty;

    [ObservableProperty]
    private string _targetId = string.Empty;

    [ObservableProperty]
    private int _currentPoints;

    [ObservableProperty]
    private bool _hasPointDebt;

    public LockOverlayViewModel(
        FocusMobileApiClient api,
        InMemoryBlockState blockState,
        INavigationService navigation,
        IPlatformBlockerService platform,
        IMainThreadDispatcher dispatcher)
    {
        _api = api;
        _blockState = blockState;
        _navigation = navigation;
        _platform = platform;
        _dispatcher = dispatcher;
        _blockState.StateChanged += OnStateChanged;
    }

    /// <summary>Zakup się powiódł: AppShell zamyka ekran blokady i uruchamia aplikację.</summary>
    public event EventHandler<string>? UnlockSucceeded;

    public void Configure(BlockedAppIntercept intercept)
    {
        ArgumentNullException.ThrowIfNull(intercept);

        BlockedAppName = intercept.TargetName;
        BlockedPackageName = intercept.PackageName;
        TargetId = intercept.TargetId;
        ErrorMessage = null;
        RefreshPoints();
    }

    public bool CanBuy(int minutes) =>
        !HasPointDebt && CurrentPoints >= PointsCalculator.CalculateUnlockCost(minutes);

    [RelayCommand]
    private Task Buy5MinutesAsync() => BuyAsync(5);

    [RelayCommand]
    private Task Buy15MinutesAsync() => BuyAsync(15);

    [RelayCommand]
    private Task Buy30MinutesAsync() => BuyAsync(30);

    [RelayCommand]
    private Task GoToTasksAsync() => _navigation.GoToTasksAsync();

    [RelayCommand]
    private void GoToHomeScreen() => _platform.NavigateToHomeScreen();

    public void Dispose() => _blockState.StateChanged -= OnStateChanged;

    private async Task BuyAsync(int minutes)
    {
        var bought = await RunAsync(() => _api.PurchaseUnlockAsync(TargetId, minutes));
        if (bought)
        {
            UnlockSucceeded?.Invoke(this, BlockedPackageName);
        }
    }

    private void OnStateChanged(object? sender, EventArgs e) => _dispatcher.Post(RefreshPoints);

    private void RefreshPoints()
    {
        if (_blockState.LatestState is { } state)
        {
            CurrentPoints = state.Profile.CurrentPoints;
            HasPointDebt = state.HasPointDebt;
        }
    }
}
