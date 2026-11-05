using Android.AccessibilityServices;
using Android.Content;
using Android.Content.PM;
using Android.Provider;
using Android.Telecom;
using Android.Views.Accessibility;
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
        "com.google.android.permissioncontroller",
        "com.android.phone",
        "com.android.server.telecom",
        "com.android.emergency",
        "com.android.dialer",
        "com.google.android.dialer",
    };

    private const long AppLabelsMaxAgeMs = 5 * 60 * 1000;

    private volatile Dictionary<string, string> _appLabels = [];
    private long _appLabelsRefreshedAt;

    private static Context Context => AndroidApplication.Context;

    /// <summary>
    /// Pyta o usługi faktycznie podpięte przez system. Sam przełącznik w ustawieniach nie wystarcza:
    /// usługa zabita przez system zostaje "włączona", ale nie dostaje już zdarzeń.
    /// </summary>
    public bool IsAccessibilityServiceEnabled()
    {
        if (Context.GetSystemService(Context.AccessibilityService) is not AccessibilityManager manager)
        {
            return false;
        }

        var running = manager.GetEnabledAccessibilityServiceList(FeedbackFlags.AllMask);
        return running?.Any(service => service.ResolveInfo?.ServiceInfo?.PackageName == Context.PackageName) == true;
    }

    /// <summary>Tryb "blokuj wszystko" dotyczy tylko aplikacji z ikoną: nie okien systemowych i usług w tle.</summary>
    public bool IsLaunchableApp(string packageName)
    {
        RefreshAppLabelsIfStale();
        return _appLabels.ContainsKey(packageName);
    }

    public string GetAppLabel(string packageName) =>
        _appLabels.TryGetValue(packageName, out var label) ? label : packageName;

    public void RefreshAppLabelsIfStale()
    {
        var now = Environment.TickCount64;
        var last = Interlocked.Read(ref _appLabelsRefreshedAt);
        if (last != 0 && now - last < AppLabelsMaxAgeMs)
        {
            return;
        }

        if (Interlocked.CompareExchange(ref _appLabelsRefreshedAt, now, last) == last)
        {
            // Zapytanie do systemu poza wątkiem usługi: OnAccessibilityEvent nie może czekać na I/O.
            _ = Task.Run(() => _appLabels = GetLaunchableApps().ToDictionary(app => app.PackageName, app => app.Label));
        }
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
        || packageName == CurrentKeyboardPackage()
        || packageName == DefaultDialerPackage()
        || packageName == Telephony.Sms.GetDefaultSmsPackage(Context);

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

    // Połączenia, także alarmowe, muszą działać przy każdej konfiguracji blokad.
    private static string? DefaultDialerPackage() =>
        (Context.GetSystemService(Context.TelecomService) as TelecomManager)?.DefaultDialerPackage;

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
