using FocusPoints.Shared.Contracts;

namespace FocusPoints.Mobile.Core.Services;

public static class BlockerStatus
{
    /// <summary>Ostrzegamy, gdy są włączone blokady aplikacji, a usługa ułatwień dostępu nie działa.</summary>
    public static bool ShouldWarn(UserStateResponse? state, IPlatformBlockerService platform)
    {
        ArgumentNullException.ThrowIfNull(platform);

        return state is not null
            && (state.Profile.BlockAllApps || state.BlockedTargets.Exists(target => target.IsEnabled && !string.IsNullOrEmpty(target.AndroidPackageName)))
            && !platform.IsAccessibilityServiceEnabled();
    }
}
