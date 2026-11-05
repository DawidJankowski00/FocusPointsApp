using FocusPoints.Mobile.Core.Services;

namespace FocusPoints.Mobile.Views.Components;

/// <summary>Stałe banery na górze ekranów: wyłączony bloker i tryb offline.</summary>
public sealed class StatusBanners : VerticalStackLayout
{
    private readonly IPlatformBlockerService _platform;
    private readonly InMemoryBlockState _blockState;
    private readonly SyncCoordinator _sync;

    public StatusBanners(IPlatformBlockerService platform, InMemoryBlockState blockState, SyncCoordinator sync)
    {
        _platform = platform;
        _blockState = blockState;
        _sync = sync;
        Spacing = 8;

        // Sekcję odświeżają zdarzenia; słabe powiązanie z cyklem życia nie jest potrzebne,
        // bo strony żyją przez cały czas działania aplikacji.
        _blockState.StateChanged += (_, _) => Dispatcher.Dispatch(Refresh);
        _sync.ConnectivityChanged += (_, _) => Dispatcher.Dispatch(Refresh);
        _sync.AppResumed += (_, _) => Dispatcher.Dispatch(Refresh);
    }

    public void Refresh()
    {
        Clear();

        if (BlockerStatus.ShouldWarn(_blockState.LatestState, _platform))
        {
            Add(UiTheme.Banner(
                "⚠️ Blokowanie aplikacji nie działa. Kliknij tutaj i w Ułatwieniach dostępu włącz FocusPoints; jeśli już jest włączone, wyłącz je i włącz ponownie.",
                UiTheme.Warning,
                _platform.OpenAccessibilitySettings));
        }

        if (BlockerStatus.ShouldWarnBattery(_blockState.LatestState, _platform))
        {
            Add(UiTheme.Banner(
                "⚠️ Telefon może opóźniać blokadę. Kliknij tutaj i pozwól FocusPoints działać bez ograniczeń baterii.",
                UiTheme.Warning,
                _platform.RequestBatteryUnrestricted));
        }

        if (_sync.IsOffline)
        {
            Add(UiTheme.Banner("📡 Tryb offline – wyświetlam ostatni zapisany stan", UiTheme.Border));
        }
    }
}
