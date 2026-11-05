using Android;
using Android.AccessibilityServices;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views.Accessibility;
using FocusPoints.Mobile.Core.Services;
using FocusPoints.Shared;
using AndroidLog = Android.Util.Log;

namespace FocusPoints.Mobile.Platforms.Android.Services;

/// <summary>
/// Wykrywa otwarcie zablokowanej aplikacji. OnAccessibilityEvent czyta tylko migawkę z RAM:
/// żadnego I/O, bo blokowanie wątku usługi grozi ANR przy każdym przełączeniu aplikacji.
/// </summary>
[Service(Name = "com.focuspoints.mobile.AppBlockerAccessibilityService", Permission = Manifest.Permission.BindAccessibilityService, Exported = true, ForegroundServiceType = ForegroundService.TypeSpecialUse)]
[IntentFilter(["android.accessibilityservice.AccessibilityService"])]
[MetaData("android.accessibilityservice", Resource = "@xml/accessibility_service_config")]
public sealed class AppBlockerAccessibilityService : AccessibilityService
{
    public const string ExtraBlockedPackage = "blocked_package";
    public const string ExtraBlockedTargetId = "blocked_target_id";
    public const string ExtraBlockedTargetName = "blocked_target_name";

    private const int NotificationId = 1001;
    private const string NotificationChannelId = "blocker";

    private readonly AndroidPlatformBlockerService _platform = new();
    private int _hydrationStarted;
    private (string Package, string? Class)? _windowBeforeHydration;
    private LauncherIconOverlay? _iconOverlay;

    protected override void OnServiceConnected()
    {
        base.OnServiceConnected();
        StartAsForeground();
        _platform.RefreshAppLabelsIfStale();
        StartHydrationIfNeeded();
        _iconOverlay = new LauncherIconOverlay(this, _platform);
        _iconOverlay.Start();
    }

    public override bool OnUnbind(Intent? intent)
    {
        _iconOverlay?.Dispose();
        _iconOverlay = null;
        return base.OnUnbind(intent);
    }

    public override void OnAccessibilityEvent(AccessibilityEvent? e)
    {
        if (e is not null)
        {
            _iconOverlay?.OnAccessibilityEvent(e);
        }

        if (e?.EventType != EventTypes.WindowStateChanged || e.PackageName?.ToString() is not { } packageName)
        {
            return;
        }

        var className = e.ClassName?.ToString();
        if (InMemoryBlockState.Current.LatestState is null)
        {
            // System mógł uruchomić samą usługę po restarcie telefonu lub zabiciu procesu UI.
            // Okno oceniamy po wczytaniu stanu: otwarta aplikacja nie wyśle już kolejnego zdarzenia.
            _windowBeforeHydration = (packageName, className);
            StartHydrationIfNeeded();
            return;
        }

        EvaluateWindow(packageName, className);
    }

    public override void OnInterrupt()
    {
    }

    private void EvaluateWindow(string packageName, string? className)
    {
        var state = InMemoryBlockState.Current;

        // Dopasowanie w RAM najpierw: lista wyjątków pyta system o launcher i klawiaturę.
        if (!state.TryMatchBlockedPackage(packageName, out var target))
        {
            return;
        }

        var blockedByMode = target!.Id == FocusConstants.GlobalTargetId;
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

    private void EvaluateWindowAfterHydration()
    {
        if (InMemoryBlockState.Current.LatestState is not null && _windowBeforeHydration is { } window)
        {
            _windowBeforeHydration = null;
            EvaluateWindow(window.Package, window.Class);
        }
    }

    /// <summary>
    /// Xiaomi (GreezeManager) zamraża proces w tle mimo podpiętej usługi dostępności: zdarzenia docierają
    /// dopiero po odmrożeniu, czyli gdy użytkownik wyjdzie z zablokowanej aplikacji.
    /// </summary>
    private void StartAsForeground()
    {
        var channel = new NotificationChannel(NotificationChannelId, "Blokowanie aplikacji", NotificationImportance.Min);
        (GetSystemService(NotificationService) as NotificationManager)?.CreateNotificationChannel(channel);

        var notification = new Notification.Builder(this, NotificationChannelId)
            .SetContentTitle("FocusPoints")
            .SetContentText("Blokowanie aplikacji jest aktywne")
            .SetSmallIcon(ApplicationInfo!.Icon)
            .SetOngoing(true)
            .Build();

        try
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(34))
            {
                StartForeground(NotificationId, notification, ForegroundService.TypeSpecialUse);
            }
            else
            {
                StartForeground(NotificationId, notification);
            }

            AndroidLog.Info(AndroidPlatformBlockerService.LogTag, "Usługa działa na pierwszym planie");
        }
        catch (Java.Lang.RuntimeException exception)
        {
            // Bez pierwszego planu blokada działa dalej, tylko na Xiaomi może reagować z opóźnieniem.
            AndroidLog.Warn(AndroidPlatformBlockerService.LogTag, $"Brak pierwszego planu: {exception.Message}");
        }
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
            new Handler(Looper.MainLooper!).Post(EvaluateWindowAfterHydration);
        });
    }
}
