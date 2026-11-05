namespace FocusPoints.Mobile.Core.Services;

public sealed record InstalledAppOption(string PackageName, string Label);

/// <summary>Funkcje Androida potrzebne ViewModelom; implementacja jest w Platforms/Android.</summary>
public interface IPlatformBlockerService
{
    bool IsAccessibilityServiceEnabled();

    void OpenAccessibilitySettings();

    bool IsBatteryUnrestricted();

    void RequestBatteryUnrestricted();

    IReadOnlyList<InstalledAppOption> GetLaunchableApps();

    bool IsSystemOrExemptPackage(string packageName);

    bool TryLaunchPackage(string packageName);

    void NavigateToHomeScreen();
}
