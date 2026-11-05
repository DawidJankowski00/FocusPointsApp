using FocusPoints.Shared.Contracts;

namespace FocusPoints.Mobile.Core.Services;

public static class BlockerStatus
{
    /// <summary>Ostrzegamy, gdy są włączone blokady aplikacji, a usługa ułatwień dostępu nie działa.</summary>
    public static bool ShouldWarn(UserStateResponse? state, IPlatformBlockerService platform)
    {
        ArgumentNullException.ThrowIfNull(platform);

        return HasAppBlocks(state) && !platform.IsAccessibilityServiceEnabled();
    }

    /// <summary>Optymalizacja baterii opóźnia blokadę: Xiaomi zamraża proces przy otwieraniu innych aplikacji.</summary>
    public static bool ShouldWarnBattery(UserStateResponse? state, IPlatformBlockerService platform)
    {
        ArgumentNullException.ThrowIfNull(platform);

        return HasAppBlocks(state) && !platform.IsBatteryUnrestricted();
    }

    private static bool HasAppBlocks(UserStateResponse? state) =>
        state is not null
        && (state.Profile.BlockAllApps || state.BlockedTargets.Exists(target => target.IsEnabled && !string.IsNullOrEmpty(target.AndroidPackageName)));
}
