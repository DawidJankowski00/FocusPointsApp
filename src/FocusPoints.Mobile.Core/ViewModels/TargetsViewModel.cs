using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FocusPoints.Mobile.Core.Services;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Models;

namespace FocusPoints.Mobile.Core.ViewModels;

public sealed partial class TargetsViewModel : ViewModelBase, IDisposable
{
    private readonly FocusMobileApiClient _api;
    private readonly InMemoryBlockState _blockState;
    private readonly IPlatformBlockerService _platform;
    private readonly INavigationService _navigation;
    private readonly IMainThreadDispatcher _dispatcher;
    private IReadOnlyList<InstalledAppOption> _installedApps = [];
    private HashSet<string> _allowedPackages = new(StringComparer.OrdinalIgnoreCase);
    private bool _isSavingAllowed;
    private bool _allowedChangedDuringSave;

    [ObservableProperty]
    private IReadOnlyList<BlockedTarget> _targets = [];

    [ObservableProperty]
    private IReadOnlyList<TargetPreset> _availablePresets = [];

    [ObservableProperty]
    private IReadOnlyList<InstalledAppOption> _filteredApps = [];

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private InstalledAppOption? _selectedApp;

    [ObservableProperty]
    private string _domains = string.Empty;

    [ObservableProperty]
    private bool _blockAllApps;

    /// <summary>Rośnie, gdy lista wyjątków zmieniła się spoza ekranu i wiersze trzeba narysować od nowa.</summary>
    [ObservableProperty]
    private int _allowedVersion;

    public TargetsViewModel(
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
        ApplyState();
    }

    public void LoadInstalledApps()
    {
        _installedApps = _platform.GetLaunchableApps();
        ApplyFilter();
    }

    public Task AddPresetAsync(TargetPreset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        return RunAsync(async () => StatusMessage = (await _api.CreateTargetAsync(preset.ToRequest())).Message);
    }

    [RelayCommand]
    private async Task AddSelectedAppAsync()
    {
        if (SelectedApp is not { } app)
        {
            ErrorMessage = "Wybierz aplikację z listy.";
            return;
        }

        var domains = Domains.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        var added = await RunAsync(async () =>
            StatusMessage = (await _api.CreateTargetAsync(new CreateBlockedTargetRequest(app.Label, app.PackageName, domains))).Message);

        if (added)
        {
            SelectedApp = null;
            Domains = string.Empty;
        }
    }

    public Task SetEnabledAsync(BlockedTarget target, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(target);
        return RunAsync(() => _api.UpdateTargetAsync(target.Id, new UpdateBlockedTargetRequest(null, null, null, enabled)));
    }

    public async Task DeleteAsync(BlockedTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (await _navigation.ConfirmAsync("Usunąć blokadę?", $"„{target.Name}” przestanie być blokowane, a jej aktywne odblokowania znikną.", "Usuń"))
        {
            await RunAsync(async () => StatusMessage = (await _api.DeleteTargetAsync(target.Id)).Message);
        }
    }

    /// <summary>W trybie "blokuj wszystko": zaznaczona = zablokowana, odznaczona = dozwolona.</summary>
    public bool IsAppBlocked(string packageName) => !_allowedPackages.Contains(packageName);

    public async Task SetBlockAllAppsAsync(bool enabled)
    {
        if (enabled == BlockAllApps)
        {
            return;
        }

        const string Warning = "Każda aplikacja z ikoną będzie wymagać punktów, poza tymi, które odznaczysz na liście. Telefon, SMS, ustawienia i FocusPoints działają zawsze. Odznacz aplikacje, które muszą działać bez przerwy, np. medyczne, bankowe i budzik.";
        if (enabled && !await _navigation.ConfirmAsync("Zablokować wszystkie aplikacje?", Warning, "Zablokuj"))
        {
            // Przełącznik na ekranie wraca do poprzedniego stanu.
            OnPropertyChanged(nameof(BlockAllApps));
            return;
        }

        await RunAsync(async () => StatusMessage = (await _api.UpdateSettingsAsync(new UpdateSettingsRequest(null, null, null, enabled))).Message);
        ApplyState();
    }

    /// <summary>Zmiany zapisują się kolejno: szybkie odznaczanie wielu aplikacji nie może gubić kliknięć.</summary>
    public async Task SetAppBlockedAsync(string packageName, bool blocked)
    {
        if (blocked)
        {
            _allowedPackages.Remove(packageName);
        }
        else
        {
            _allowedPackages.Add(packageName);
        }

        _allowedChangedDuringSave = true;
        if (_isSavingAllowed)
        {
            return;
        }

        _isSavingAllowed = true;
        ErrorMessage = null;
        try
        {
            while (_allowedChangedDuringSave)
            {
                _allowedChangedDuringSave = false;
                await _api.UpdateSettingsAsync(new UpdateSettingsRequest(null, null, null, null, _allowedPackages.ToList()));
            }
        }
        catch (MobileApiException exception)
        {
            ErrorMessage = exception.Message;
            _allowedChangedDuringSave = false;
        }
        finally
        {
            _isSavingAllowed = false;
            ApplyState();
        }
    }

    public void Dispose() => _blockState.StateChanged -= OnStateChanged;

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    private void ApplyFilter() =>
        FilteredApps = _installedApps
            .Where(app => string.IsNullOrWhiteSpace(SearchText)
                || app.Label.Contains(SearchText.Trim(), StringComparison.CurrentCultureIgnoreCase)
                || app.PackageName.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();

    private void OnStateChanged(object? sender, EventArgs e) => _dispatcher.Post(ApplyState);

    private void ApplyState()
    {
        Targets = _blockState.LatestState?.BlockedTargets ?? [];
        var names = Targets.Select(target => target.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        AvailablePresets = TargetPresets.All.Where(preset => !names.Contains(preset.Name)).ToList();

        var profile = _blockState.LatestState?.Profile;
        BlockAllApps = profile?.BlockAllApps ?? false;

        // Podczas zapisu lista na ekranie jest nowsza niż stan z serwera.
        if (!_isSavingAllowed)
        {
            var allowed = new HashSet<string>(profile?.AllowedAndroidPackages ?? [], StringComparer.OrdinalIgnoreCase);
            if (!allowed.SetEquals(_allowedPackages))
            {
                _allowedPackages = allowed;
                AllowedVersion++;
            }
        }
    }
}
