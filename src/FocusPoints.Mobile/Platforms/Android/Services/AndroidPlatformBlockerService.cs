using Android.Content;
using Android.Content.PM;
using Android.Provider;
using FocusPoints.Mobile.Core.Services;
using AndroidApplication = Android.App.Application;
using AndroidSettings = Android.Provider.Settings;

namespace FocusPoints.Mobile.Platforms.Android.Services;

public sealed class AndroidPlatformBlockerService : IPlatformBlockerService
{
    public const string ServiceComponent = "com.focuspoints.mobile/com.focuspoints.mobile.AppBlockerAccessibilityService";

    // Bez tej listy klawiatura lub launcher wywoływałyby ekran blokady i zablokowały telefon.
    private static readonly HashSet<string> SystemPackages = new(StringComparer.Ordinal)
    {
        "com.focuspoints.mobile",
        "com.android.systemui",
        "com.android.settings",
        "com.google.android.packageinstaller",
        "com.android.permissioncontroller",
    };

    private static Context Context => AndroidApplication.Context;

    public bool IsAccessibilityServiceEnabled()
    {
        var enabled = AndroidSettings.Secure.GetString(Context.ContentResolver, AndroidSettings.Secure.EnabledAccessibilityServices);
        return enabled is not null && enabled.Split(':').Contains(ServiceComponent, StringComparer.OrdinalIgnoreCase);
    }

    public void OpenAccessibilitySettings()
    {
        var intent = new Intent(AndroidSettings.ActionAccessibilitySettings);
        intent.AddFlags(ActivityFlags.NewTask);
        Context.StartActivity(intent);
    }

    public IReadOnlyList<InstalledAppOption> GetLaunchableApps()
    {
        var packageManager = Context.PackageManager!;
        var intent = new Intent(Intent.ActionMain);
        intent.AddCategory(Intent.CategoryLauncher);

        return QueryActivities(packageManager, intent)
            .Where(info => info.ActivityInfo?.PackageName is { } name && name != Context.PackageName)
            .Select(info => new InstalledAppOption(info.ActivityInfo!.PackageName!, info.LoadLabel(packageManager) ?? info.ActivityInfo.PackageName!))
            .DistinctBy(app => app.PackageName)
            .OrderBy(app => app.Label, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public bool IsSystemOrExemptPackage(string packageName) =>
        SystemPackages.Contains(packageName)
        || packageName == CurrentLauncherPackage()
        || packageName == CurrentKeyboardPackage();

    public bool TryLaunchPackage(string packageName)
    {
        var intent = Context.PackageManager?.GetLaunchIntentForPackage(packageName);
        if (intent is null)
        {
            return false;
        }

        intent.AddFlags(ActivityFlags.NewTask);
        Context.StartActivity(intent);
        return true;
    }

    public void NavigateToHomeScreen()
    {
        var intent = new Intent(Intent.ActionMain);
        intent.AddCategory(Intent.CategoryHome);
        intent.AddFlags(ActivityFlags.NewTask);
        Context.StartActivity(intent);
    }

    private static string? CurrentLauncherPackage()
    {
        var intent = new Intent(Intent.ActionMain);
        intent.AddCategory(Intent.CategoryHome);
        return ResolveActivity(Context.PackageManager!, intent)?.ActivityInfo?.PackageName;
    }

    private static string? CurrentKeyboardPackage() =>
        AndroidSettings.Secure.GetString(Context.ContentResolver, AndroidSettings.Secure.DefaultInputMethod)?.Split('/')[0];

    private static IList<ResolveInfo> QueryActivities(PackageManager packageManager, Intent intent)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            return packageManager.QueryIntentActivities(intent, PackageManager.ResolveInfoFlags.Of(0));
        }

#pragma warning disable CA1422 // Starsza ścieżka tylko dla Androida poniżej 13.
        return packageManager.QueryIntentActivities(intent, (PackageInfoFlags)0);
#pragma warning restore CA1422
    }

    private static ResolveInfo? ResolveActivity(PackageManager packageManager, Intent intent)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            return packageManager.ResolveActivity(intent, PackageManager.ResolveInfoFlags.Of((long)PackageInfoFlags.MatchDefaultOnly));
        }

#pragma warning disable CA1422 // Starsza ścieżka tylko dla Androida poniżej 13.
        return packageManager.ResolveActivity(intent, PackageInfoFlags.MatchDefaultOnly);
#pragma warning restore CA1422
    }
}
