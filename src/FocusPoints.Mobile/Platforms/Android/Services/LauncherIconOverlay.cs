using System.Collections.Concurrent;
using System.Diagnostics;
using Android.AccessibilityServices;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Views.Accessibility;
using Android.Widget;
using FocusPoints.Mobile.Core.Services;
using AndroidCanvas = Android.Graphics.Canvas;
using AndroidColor = Android.Graphics.Color;
using AndroidFormat = Android.Graphics.Format;
using AndroidLog = Android.Util.Log;
using AndroidPath = Android.Graphics.Path;
using AndroidRect = Android.Graphics.Rect;
using AndroidRectF = Android.Graphics.RectF;

namespace FocusPoints.Mobile.Platforms.Android.Services;

/// <summary>
/// Prototyp: rysuje szarą kopię ikony nad ikoną zablokowanej aplikacji na ekranie głównym.
/// Launcher należy do producenta, więc pozycje ikon czytamy z drzewa dostępności launchera.
/// Stuknięcia przechodzą przez nakładkę, a treść innych aplikacji nie jest odczytywana.
/// Odczyt idzie w tle, jeden naraz: każdy węzeł drzewa to zapytanie do innego procesu,
/// a launcher podczas przesuwania strony wysyła zdarzenia szybciej, niż da się je obsłużyć.
/// </summary>
internal sealed class LauncherIconOverlay : IDisposable
{
    private const int RefreshDelayMs = 16;
    private const int RetryWithoutLabelsMs = 1000;
    private const int MaxCachedIcons = 64;
    private const long DefaultNotificationTimeoutMs = 100;

    // Zmierzone co do piksela na launcherze Xiaomi: w komórce szerokości 301 px ikona ma 191 px i promień rogów 51 px.
    private const float IconWidthRatio = 191f / 301f;
    private const float IconCornerRatio = 51f / 191f;

    // W siatce pod ikoną jest podpis, więc ikona leży wyżej niż środek komórki; w doku jest wyśrodkowana.
    private const float LabelShiftRatio = 30f / 301f;
    private const float DockStartRatio = 0.85f;

    private readonly AccessibilityService _service;
    private readonly AndroidPlatformBlockerService _platform;
    private readonly Handler _handler = new(Looper.MainLooper!);
    private readonly Dictionary<(string Package, int Size), Bitmap> _icons = [];
    private readonly Dictionary<string, ImageView> _views = [];
    private readonly ConcurrentDictionary<string, bool> _exemptPackages = new();
    private readonly ColorMatrixColorFilter _grayscale;
    private FrameLayout? _root;
    private string _shownIcons = string.Empty;
    private volatile string? _launcherPackage;
    private bool _refreshPending;
    private bool _refreshRunning;
    private bool _refreshAgain;
    private bool _launcherEventsEnabled;
    private bool _disposed;
    private int _windowGeneration;

    public LauncherIconOverlay(AccessibilityService service, AndroidPlatformBlockerService platform)
    {
        _service = service;
        _platform = platform;

        var matrix = new ColorMatrix();
        matrix.SetSaturation(0);
        _grayscale = new ColorMatrixColorFilter(matrix);
    }

    public void Start()
    {
        _launcherPackage = AndroidPlatformBlockerService.GetLauncherPackage();
        InMemoryBlockState.Current.StateChanged += OnBlockStateChanged;
        ScheduleRefresh(RefreshDelayMs);
    }

    public void Dispose()
    {
        _disposed = true;
        InMemoryBlockState.Current.StateChanged -= OnBlockStateChanged;
        _handler.RemoveCallbacksAndMessages(null);
        Hide();
        _handler.Dispose();
        _grayscale.Dispose();
    }

    public void OnAccessibilityEvent(AccessibilityEvent e)
    {
        var packageName = e.PackageName?.ToString();
        if (packageName is null || packageName == _service.PackageName)
        {
            return;
        }

        switch (e.EventType)
        {
            case EventTypes.WindowStateChanged:
                _launcherPackage = AndroidPlatformBlockerService.GetLauncherPackage();
                _exemptPackages.Clear();
                if (packageName != _launcherPackage)
                {
                    _windowGeneration++;
                    Hide();
                }

                ScheduleRefresh(RefreshDelayMs);
                break;

            case EventTypes.WindowContentChanged when packageName == _launcherPackage:
                ScheduleRefresh(RefreshDelayMs);
                break;
        }
    }

    private void OnBlockStateChanged(object? sender, EventArgs e) =>
        _handler.Post(() => ScheduleRefresh(RefreshDelayMs));

    private void ScheduleRefresh(int delayMs)
    {
        if (_disposed)
        {
            return;
        }

        if (_refreshRunning)
        {
            _refreshAgain = true;
        }
        else if (!_refreshPending)
        {
            _refreshPending = true;
            _handler.PostDelayed(StartRefresh, delayMs);
        }
    }

    private void StartRefresh()
    {
        _refreshPending = false;
        if (_disposed)
        {
            return;
        }

        _refreshRunning = true;
        var generation = _windowGeneration;
        _ = Task.Run(() =>
        {
            List<(string Package, AndroidRect Bounds)>? icons = null;
            var timer = Stopwatch.StartNew();
            try
            {
                icons = ReadBlockedIcons();
            }
            finally
            {
                AndroidLog.Debug(AndroidPlatformBlockerService.LogTag, $"Odczyt ikon: {timer.ElapsedMilliseconds} ms");
                _handler.Post(() => FinishRefresh(icons, generation));
            }
        });
    }

    /// <summary>Wątek w tle. Null: na wierzchu nie ma launchera.</summary>
    private List<(string Package, AndroidRect Bounds)>? ReadBlockedIcons()
    {
        _platform.RefreshAppLabelsIfStale();

        var root = _service.RootInActiveWindow;
        if (root is null || root.PackageName?.ToString() != _launcherPackage)
        {
            return null;
        }

        var icons = new List<(string Package, AndroidRect Bounds)>();
        CollectBlockedIcons(root, icons);
        return icons;
    }

    private void CollectBlockedIcons(AccessibilityNodeInfo node, List<(string Package, AndroidRect Bounds)> icons)
    {
        var className = node.ClassName;
        if (className is not null && className.EndsWith("AppWidgetHostView", StringComparison.Ordinal))
        {
            // Widżety to najgłębsza część drzewa, a ikon aplikacji w nich nie ma.
            return;
        }

        var label = node.Text;
        if (!string.IsNullOrEmpty(label)
            && node.Clickable
            && node.VisibleToUser
            && _platform.GetPackageForLabel(label) is { } packageName
            && InMemoryBlockState.Current.TryMatchBlockedPackage(packageName, out _)
            && !_exemptPackages.GetOrAdd(packageName, _platform.IsSystemOrExemptPackage))
        {
            var bounds = new AndroidRect();
            node.GetBoundsInScreen(bounds);
            icons.Add((packageName, bounds));
        }

        for (var i = 0; i < node.ChildCount; i++)
        {
            if (node.GetChild(i) is { } child)
            {
                CollectBlockedIcons(child, icons);
            }
        }
    }

    private void FinishRefresh(List<(string Package, AndroidRect Bounds)>? icons, int generation)
    {
        _refreshRunning = false;
        if (_disposed)
        {
            return;
        }

        // Odczyt sprzed otwarcia aplikacji nie może narysować ikon nad tą aplikacją.
        if (generation == _windowGeneration)
        {
            SetLauncherEventsEnabled(icons is not null);
            if (icons is null)
            {
                Hide();
            }
            else
            {
                Show(icons);
            }
        }

        if (_refreshAgain || generation != _windowGeneration)
        {
            _refreshAgain = false;
            ScheduleRefresh(RefreshDelayMs);
        }
        else if (icons is not null && !_platform.HasAppLabels)
        {
            ScheduleRefresh(RetryWithoutLabelsMs);
        }
    }

    private void Show(List<(string Package, AndroidRect Bounds)> icons)
    {
        var shownIcons = string.Join(';', icons.Select(icon => $"{icon.Package}:{icon.Bounds.ToShortString()}"));
        if (shownIcons == _shownIcons)
        {
            return;
        }

        if (icons.Count == 0)
        {
            Hide();
            return;
        }

        var root = EnsureRoot();
        var shown = new HashSet<string>();
        foreach (var (packageName, bounds) in icons)
        {
            if (PlaceIcon(root, packageName, bounds))
            {
                shown.Add(packageName);
            }
        }

        foreach (var (packageName, view) in _views)
        {
            view.Visibility = shown.Contains(packageName) ? ViewStates.Visible : ViewStates.Gone;
        }

        _shownIcons = shownIcons;
    }

    /// <summary>Przy samym przesunięciu zmienia tylko pozycję widoku: bez układania całego okna od nowa.</summary>
    private bool PlaceIcon(FrameLayout root, string packageName, AndroidRect bounds)
    {
        var size = (int)MathF.Round(bounds.Width() * IconWidthRatio);
        if (size <= 0 || CreateIcon(packageName, size) is not { } bitmap)
        {
            return false;
        }

        if (!_views.TryGetValue(packageName, out var view))
        {
            view = new ImageView(_service);
            view.SetColorFilter(_grayscale);
            root.AddView(view, new FrameLayout.LayoutParams(size, size));
            _views[packageName] = view;
            view.SetImageBitmap(bitmap);
        }
        else if (view.LayoutParameters is { } layout && layout.Width != size)
        {
            layout.Width = size;
            layout.Height = size;
            view.LayoutParameters = layout;
            view.SetImageBitmap(bitmap);
        }

        view.TranslationX = bounds.Left + ((bounds.Width() - size) / 2);
        view.TranslationY = IconTop(bounds, size);
        return true;
    }

    private int IconTop(AndroidRect bounds, int size)
    {
        var isInDock = bounds.Bottom > _service.Resources!.DisplayMetrics!.HeightPixels * DockStartRatio;
        var centered = bounds.Top + ((bounds.Height() - size) / 2);
        return isInDock ? centered : centered - (int)MathF.Round(bounds.Width() * LabelShiftRatio);
    }

    private Bitmap? CreateIcon(string packageName, int size)
    {
        if (_icons.TryGetValue((packageName, size), out var cached))
        {
            return cached;
        }

        Drawable? drawable;
        try
        {
            drawable = _service.PackageManager!.GetApplicationIcon(packageName);
        }
        catch (PackageManager.NameNotFoundException)
        {
            return null;
        }

        var bitmap = Bitmap.CreateBitmap(size, size, Bitmap.Config.Argb8888!);
        var canvas = new AndroidCanvas(bitmap);

        // Kształt jak na launcherze: maska systemowa ikony mogłaby zostawić kolorowe rogi oryginału.
        var corner = size * IconCornerRatio;
        var clip = new AndroidPath();
        clip.AddRoundRect(new AndroidRectF(0, 0, size, size), corner, corner, AndroidPath.Direction.Cw!);
        canvas.ClipPath(clip);

        if (drawable is AdaptiveIconDrawable adaptive)
        {
            // Warstwy ikony adaptacyjnej są o połowę większe niż jej widoczna część.
            var margin = size / 4;
            DrawLayer(canvas, adaptive.Background, -margin, size + margin);
            DrawLayer(canvas, adaptive.Foreground, -margin, size + margin);
        }
        else
        {
            canvas.DrawColor(AndroidColor.White);
            DrawLayer(canvas, drawable, 0, size);
        }

        // Animacja wejścia na ekran główny daje wiele chwilowych rozmiarów.
        if (_icons.Count >= MaxCachedIcons)
        {
            _icons.Clear();
        }

        _icons[(packageName, size)] = bitmap;
        return bitmap;
    }

    private static void DrawLayer(AndroidCanvas canvas, Drawable? layer, int start, int end)
    {
        if (layer is not null)
        {
            layer.SetBounds(start, start, end, end);
            layer.Draw(canvas);
        }
    }

    private FrameLayout EnsureRoot()
    {
        if (_root is not null)
        {
            return _root;
        }

        var flags = WindowManagerFlags.NotTouchable | WindowManagerFlags.NotFocusable | WindowManagerFlags.LayoutInScreen | WindowManagerFlags.LayoutNoLimits;
        var layout = new WindowManagerLayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.MatchParent,
            WindowManagerTypes.AccessibilityOverlay,
            flags,
            AndroidFormat.Translucent)
        {
            Gravity = GravityFlags.Top | GravityFlags.Left,
        };

        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            layout.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.Always;
        }

        _root = new FrameLayout(_service);
        WindowManager.AddView(_root, layout);
        return _root;
    }

    private void Hide()
    {
        if (_root is not null)
        {
            WindowManager.RemoveView(_root);
            _root.Dispose();
            _root = null;
        }

        _views.Clear();
        _shownIcons = string.Empty;
    }

    /// <summary>
    /// Zdarzenia zawartości i brak bufora tylko przy launcherze:
    /// inne aplikacje nie budzą procesu i nie zużywają baterii.
    /// </summary>
    private void SetLauncherEventsEnabled(bool enabled)
    {
        if (enabled == _launcherEventsEnabled || _service.ServiceInfo is not { } info)
        {
            return;
        }

        info.EventTypes = enabled
            ? EventTypes.WindowStateChanged | EventTypes.WindowContentChanged
            : EventTypes.WindowStateChanged;
        info.NotificationTimeout = enabled ? 0 : DefaultNotificationTimeoutMs;
        _service.SetServiceInfo(info);
        _launcherEventsEnabled = enabled;
    }

    private IWindowManager WindowManager => _service.GetSystemService(global::Android.Content.Context.WindowService).JavaCast<IWindowManager>()!;
}
