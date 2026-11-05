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
/// </summary>
internal sealed class LauncherIconOverlay : IDisposable
{
    private const int RefreshDelayMs = 150;
    private const int AfterScrollDelayMs = 300;
    private const int RetryWithoutLabelsMs = 1000;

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
    private readonly ColorMatrixColorFilter _grayscale;
    private FrameLayout? _root;
    private string _shownIcons = string.Empty;
    private bool _refreshPending;
    private bool _launcherEventsEnabled;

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
        InMemoryBlockState.Current.StateChanged += OnBlockStateChanged;
        ScheduleRefresh(RefreshDelayMs);
    }

    public void Dispose()
    {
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

        var fromLauncher = packageName == AndroidPlatformBlockerService.GetLauncherPackage();
        switch (e.EventType)
        {
            case EventTypes.WindowStateChanged:
                if (!fromLauncher)
                {
                    Hide();
                }

                ScheduleRefresh(RefreshDelayMs);
                break;

            case EventTypes.ViewScrolled when fromLauncher:
                // Szare ikony nie nadążyłyby za przesuwaniem strony: wracają po jego końcu.
                Hide();
                ScheduleRefresh(AfterScrollDelayMs);
                break;

            case EventTypes.WindowContentChanged when fromLauncher:
                ScheduleRefresh(RefreshDelayMs);
                break;
        }
    }

    private void OnBlockStateChanged(object? sender, EventArgs e) => ScheduleRefresh(RefreshDelayMs);

    private void ScheduleRefresh(int delayMs)
    {
        if (_refreshPending)
        {
            return;
        }

        _refreshPending = true;
        _handler.PostDelayed(Refresh, delayMs);
    }

    private void Refresh()
    {
        _refreshPending = false;
        _platform.RefreshAppLabelsIfStale();

        var launcher = AndroidPlatformBlockerService.GetLauncherPackage();
        var root = _service.RootInActiveWindow;
        if (root is null || root.PackageName?.ToString() != launcher)
        {
            SetLauncherEventsEnabled(false);
            Hide();
            return;
        }

        SetLauncherEventsEnabled(true);
        if (!_platform.HasAppLabels)
        {
            ScheduleRefresh(RetryWithoutLabelsMs);
            return;
        }

        var icons = new List<(string Package, AndroidRect Bounds)>();
        CollectBlockedIcons(root, icons);
        Show(icons);
    }

    private void CollectBlockedIcons(AccessibilityNodeInfo node, List<(string Package, AndroidRect Bounds)> icons)
    {
        var label = node.Text;
        if (!string.IsNullOrEmpty(label)
            && node.Clickable
            && node.VisibleToUser
            && _platform.GetPackageForLabel(label) is { } packageName
            && InMemoryBlockState.Current.TryMatchBlockedPackage(packageName, out _)
            && !_platform.IsSystemOrExemptPackage(packageName))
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
        root.RemoveAllViews();
        foreach (var (packageName, bounds) in icons)
        {
            AddIcon(root, packageName, bounds);
        }

        _shownIcons = shownIcons;
        AndroidLog.Info(AndroidPlatformBlockerService.LogTag, $"Szare ikony: {shownIcons}");
    }

    private void AddIcon(FrameLayout root, string packageName, AndroidRect bounds)
    {
        var size = (int)MathF.Round(bounds.Width() * IconWidthRatio);
        if (size <= 0 || CreateIcon(packageName, size) is not { } bitmap)
        {
            return;
        }

        var image = new ImageView(_service);
        image.SetImageBitmap(bitmap);
        image.SetColorFilter(_grayscale);

        var layout = new FrameLayout.LayoutParams(size, size)
        {
            LeftMargin = bounds.Left + ((bounds.Width() - size) / 2),
            TopMargin = IconTop(bounds, size),
        };
        root.AddView(image, layout);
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

        _shownIcons = string.Empty;
    }

    /// <summary>Zdarzenia zawartości tylko przy launcherze: inne aplikacje nie budzą procesu i nie zużywają baterii.</summary>
    private void SetLauncherEventsEnabled(bool enabled)
    {
        if (enabled == _launcherEventsEnabled || _service.ServiceInfo is not { } info)
        {
            return;
        }

        info.EventTypes = enabled
            ? EventTypes.WindowStateChanged | EventTypes.WindowContentChanged | EventTypes.ViewScrolled
            : EventTypes.WindowStateChanged;
        _service.SetServiceInfo(info);
        _launcherEventsEnabled = enabled;
    }

    private IWindowManager WindowManager => _service.GetSystemService(global::Android.Content.Context.WindowService).JavaCast<IWindowManager>()!;
}
