using Android;
using Android.AccessibilityServices;
using Android.App;
using Android.Content;
using Android.Views.Accessibility;
using FocusPoints.Mobile.Core.Services;
using FocusPoints.Shared;
using AndroidLog = Android.Util.Log;

namespace FocusPoints.Mobile.Platforms.Android.Services;

/// <summary>
/// Wykrywa otwarcie zablokowanej aplikacji. OnAccessibilityEvent czyta tylko migawkę z RAM:
/// żadnego I/O, bo blokowanie wątku usługi grozi ANR przy każdym przełączeniu aplikacji.
/// </summary>
[Service(Name = "com.focuspoints.mobile.AppBlockerAccessibilityService", Permission = Manifest.Permission.BindAccessibilityService, Exported = true)]
[IntentFilter(["android.accessibilityservice.AccessibilityService"])]
[MetaData("android.accessibilityservice", Resource = "@xml/accessibility_service_config")]
public sealed class AppBlockerAccessibilityService : AccessibilityService
{
    public const string ExtraBlockedPackage = "blocked_package";
    public const string ExtraBlockedTargetId = "blocked_target_id";
    public const string ExtraBlockedTargetName = "blocked_target_name";

    private readonly AndroidPlatformBlockerService _platform = new();
    private int _hydrationStarted;

    protected override void OnServiceConnected()
    {
        base.OnServiceConnected();
        _platform.RefreshAppLabelsIfStale();
        StartHydrationIfNeeded();
    }

    public override void OnAccessibilityEvent(AccessibilityEvent? e)
    {
        if (e?.EventType != EventTypes.WindowStateChanged || e.PackageName?.ToString() is not { } packageName)
        {
            return;
        }

        var state = InMemoryBlockState.Current;
        if (state.LatestState is null)
        {
            // System mógł uruchomić samą usługę po restarcie telefonu lub zabiciu procesu UI.
            StartHydrationIfNeeded();
            return;
        }

        // Dopasowanie w RAM najpierw: lista wyjątków pyta system o launcher i klawiaturę.
        if (!state.TryMatchBlockedPackage(packageName, out var target))
        {
            return;
        }

        var blockedByMode = target!.Id == FocusConstants.GlobalTargetId;
        var className = e.ClassName?.ToString();
        if ((blockedByMode && (!_platform.IsLaunchableApp(packageName) || !_platform.IsActivityWindow(packageName, className)))
            || _platform.IsSystemOrExemptPackage(packageName)
            || !state.ShouldIntercept(packageName))
        {
            return;
        }

        AndroidLog.Info(AndroidPlatformBlockerService.LogTag, $"Blokada {packageName}/{className} ({target.Id})");

        var intent = new Intent(this, typeof(MainActivity));
        intent.AddFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        intent.PutExtra(ExtraBlockedPackage, packageName);
        intent.PutExtra(ExtraBlockedTargetId, target.Id);
        // Tryb "blokuj wszystko" nie ma własnej blokady z nazwą: pokazujemy nazwę aplikacji.
        intent.PutExtra(ExtraBlockedTargetName, blockedByMode ? _platform.GetAppLabel(packageName) : target.Name);
        StartActivity(intent);
    }

    public override void OnInterrupt()
    {
    }

    private void StartHydrationIfNeeded()
    {
        if (InMemoryBlockState.Current.LatestState is not null || Interlocked.Exchange(ref _hydrationStarted, 1) == 1)
        {
            return;
        }

        var cache = IPlatformApplication.Current?.Services.GetService<LocalCacheDatabase>();
        if (cache is null)
        {
            _hydrationStarted = 0;
            return;
        }

        _ = Task.Run(async () =>
        {
            await cache.EnsureHydratedAsync().ConfigureAwait(false);
            // Pusty cache (np. przed logowaniem) nie może zablokować kolejnych prób po zalogowaniu.
            _hydrationStarted = 0;
        });
    }
}
