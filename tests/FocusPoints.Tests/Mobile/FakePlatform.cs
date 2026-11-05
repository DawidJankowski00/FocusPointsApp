using FocusPoints.Mobile.Core.Services;

namespace FocusPoints.Tests.Mobile;

public sealed class FakeNavigation : INavigationService
{
    public List<string> Calls { get; } = [];

    public bool ConfirmResult { get; set; } = true;

    public Task GoToTasksAsync()
    {
        Calls.Add("tasks");
        return Task.CompletedTask;
    }

    public Task ShowCreateTaskAsync()
    {
        Calls.Add("create");
        return Task.CompletedTask;
    }

    public Task ShowHistoryAsync()
    {
        Calls.Add("history");
        return Task.CompletedTask;
    }

    public Task CloseModalAsync()
    {
        Calls.Add("close");
        return Task.CompletedTask;
    }

    public Task<bool> ConfirmAsync(string title, string message, string accept)
    {
        Calls.Add($"confirm:{title}");
        return Task.FromResult(ConfirmResult);
    }
}

public sealed class FakePlatform : IPlatformBlockerService
{
    public bool AccessibilityEnabled { get; set; } = true;

    public List<string> Calls { get; } = [];

    public IReadOnlyList<InstalledAppOption> Apps { get; set; } = [];

    public bool IsAccessibilityServiceEnabled() => AccessibilityEnabled;

    public void OpenAccessibilitySettings() => Calls.Add("settings");

    public bool BatteryUnrestricted { get; set; } = true;

    public bool IsBatteryUnrestricted() => BatteryUnrestricted;

    public void RequestBatteryUnrestricted() => Calls.Add("battery");

    public IReadOnlyList<InstalledAppOption> GetLaunchableApps() => Apps;

    public bool IsSystemOrExemptPackage(string packageName) => false;

    public bool TryLaunchPackage(string packageName)
    {
        Calls.Add($"launch:{packageName}");
        return true;
    }

    public void NavigateToHomeScreen() => Calls.Add("home");
}
