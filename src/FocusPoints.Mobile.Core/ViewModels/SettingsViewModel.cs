using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FocusPoints.Mobile.Core.Services;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Models;

namespace FocusPoints.Mobile.Core.ViewModels;

public sealed partial class SettingsViewModel : ViewModelBase, IDisposable
{
    private readonly FocusMobileApiClient _api;
    private readonly InMemoryBlockState _blockState;
    private readonly IPlatformBlockerService _platform;
    private readonly INavigationService _navigation;
    private readonly IMainThreadDispatcher _dispatcher;

    [ObservableProperty]
    private bool _isBlockerEnabled;

    [ObservableProperty]
    private string _apiBaseUrl = string.Empty;

    [ObservableProperty]
    private string? _healthStatus;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private bool _isLoggedIn;

    [ObservableProperty]
    private string? _userEmail;

    [ObservableProperty]
    private string? _userId;

    [ObservableProperty]
    private RolloverMode _rolloverMode;

    [ObservableProperty]
    private bool _allowNegativeBalance = true;

    [ObservableProperty]
    private string _timeZoneId = TimeZoneInfo.Local.Id;

    public SettingsViewModel(
        FocusMobileApiClient api,
        InMemoryBlockState blockState,
        IPlatformBlockerService platform,
        INavigationService navigation,
        IMainThreadDispatcher dispatcher)
    {
        _api = api;
        _blockState = blockState;
        _platform = platform;
        _navigation = navigation;
        _dispatcher = dispatcher;
        _blockState.StateChanged += OnStateChanged;
    }

    /// <summary>Wywoływane przy każdym pokazaniu ekranu: stan usługi mógł się zmienić w ustawieniach systemu.</summary>
    public async Task OnAppearingAsync()
    {
        IsBlockerEnabled = _platform.IsAccessibilityServiceEnabled();
        ApiBaseUrl = await _api.GetApiBaseUrlAsync();
        await RefreshAccountAsync();
    }

    [RelayCommand]
    private void OpenAccessibilitySettings() => _platform.OpenAccessibilitySettings();

    [RelayCommand]
    private async Task CheckConnectionAsync()
    {
        HealthStatus = null;
        await RunAsync(async () =>
        {
            await _api.SetApiBaseUrlAsync(ApiBaseUrl);
            var health = await _api.CheckHealthAsync();
            HealthStatus = $"Status: {health.Status}, magazyn: {health.Storage}";
        });
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        await RunAsync(async () =>
        {
            await _api.SetApiBaseUrlAsync(ApiBaseUrl);
            await _api.LoginLocalDevAsync(Email);
            Email = string.Empty;
        });
        await RefreshAccountAsync();
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        await _api.LogoutAsync();
        await RefreshAccountAsync();
    }

    [RelayCommand]
    private Task OpenHistoryAsync() => _navigation.ShowHistoryAsync();

    public Task SetRolloverModeAsync(RolloverMode mode) =>
        mode == RolloverMode ? Task.CompletedTask : UpdateAsync(new UpdateSettingsRequest(mode, null, null));

    public Task SetAllowNegativeBalanceAsync(bool allow) =>
        allow == AllowNegativeBalance ? Task.CompletedTask : UpdateAsync(new UpdateSettingsRequest(null, null, allow));

    public void Dispose() => _blockState.StateChanged -= OnStateChanged;

    private async Task UpdateAsync(UpdateSettingsRequest request)
    {
        await RunAsync(async () => StatusMessage = (await _api.UpdateSettingsAsync(request)).Message);
        ApplyProfile();
    }

    private async Task RefreshAccountAsync()
    {
        var session = await _api.GetValidSessionAsync();
        IsLoggedIn = session is not null;
        UserEmail = session?.Email;
        UserId = session?.UserId;
        ApplyProfile();
    }

    private void OnStateChanged(object? sender, EventArgs e) => _dispatcher.Post(() => _ = RefreshAccountAsync());

    private void ApplyProfile()
    {
        if (_blockState.LatestState?.Profile is { } profile)
        {
            RolloverMode = profile.RolloverMode;
            AllowNegativeBalance = profile.AllowNegativeBalance;
            TimeZoneId = profile.TimeZoneId;
        }
    }
}
