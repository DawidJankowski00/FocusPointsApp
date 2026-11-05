using FocusPoints.Shared.Services;

namespace FocusPoints.Mobile.Core.Services;

/// <summary>Utrzymuje świeżość stanu między serwerem, SQLite a RAM: start, wznowienie, co 60 s i wygaśnięcie sesji.</summary>
public sealed class SyncCoordinator : IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(60);

    private readonly FocusMobileApiClient _api;
    private readonly LocalCacheDatabase _cache;
    private readonly InMemoryBlockState _blockState;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private ITimer? _periodicTimer;
    private ITimer? _expiryTimer;

    public SyncCoordinator(FocusMobileApiClient api, LocalCacheDatabase cache, InMemoryBlockState blockState, TimeProvider timeProvider)
    {
        _api = api;
        _cache = cache;
        _blockState = blockState;
        _timeProvider = timeProvider;
        _blockState.StateChanged += OnStateChanged;
    }

    /// <summary>Wskazuje, że najnowszy stan pochodzi z cache, bo serwer jest nieosiągalny.</summary>
    public bool IsOffline { get; private set; }

    public event EventHandler? ConnectivityChanged;

    /// <summary>Powrót do aplikacji: użytkownik mógł zmienić ustawienia systemu.</summary>
    public event EventHandler? AppResumed;

    public event EventHandler? UnlockExpired;

    public async Task InitializeOnStartupAsync()
    {
        await _cache.EnsureHydratedAsync().ConfigureAwait(false);
        await RefreshNowAsync().ConfigureAwait(false);
    }

    public Task OnAppResumedAsync()
    {
        AppResumed?.Invoke(this, EventArgs.Empty);
        return RefreshNowAsync();
    }

    public void StartPeriodicRefresh()
    {
        _periodicTimer ??= _timeProvider.CreateTimer(_ => _ = RefreshNowAsync(), null, RefreshInterval, RefreshInterval);
    }

    public void StopPeriodicRefresh()
    {
        _periodicTimer?.Dispose();
        _periodicTimer = null;
    }

    /// <summary>Błąd sieci zostawia poprzedni stan: blokowanie działa dalej na ostatnich danych.</summary>
    public async Task RefreshNowAsync()
    {
        if (!await _gate.WaitAsync(0).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            if (await _api.GetValidSessionAsync().ConfigureAwait(false) is null)
            {
                SetOffline(false);
                return;
            }

            await _api.GetStateAsync().ConfigureAwait(false);
            SetOffline(false);
        }
        catch (MobileApiException exception)
        {
            SetOffline(exception.IsNetworkError);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _blockState.StateChanged -= OnStateChanged;
        StopPeriodicRefresh();
        _expiryTimer?.Dispose();
        _gate.Dispose();
    }

    private void SetOffline(bool offline)
    {
        if (IsOffline != offline)
        {
            IsOffline = offline;
            ConnectivityChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        _expiryTimer?.Dispose();
        _expiryTimer = null;

        var state = _blockState.LatestState;
        if (state is null)
        {
            return;
        }

        var now = _blockState.EstimatedServerUtcNow;
        if (BlockEvaluator.GetNextExpiryUtc(state, now) is { } next)
        {
            _expiryTimer = _timeProvider.CreateTimer(_ => UnlockExpired?.Invoke(this, EventArgs.Empty), null, next - now, Timeout.InfiniteTimeSpan);
        }
    }
}
