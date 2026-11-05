using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.View;
using FocusPoints.Mobile.Core.Services;
using FocusPoints.Mobile.Platforms.Android.Services;

namespace FocusPoints.Mobile;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        // Ciemny motyw aplikacji: ikony paska statusu muszą być jasne.
        if (Window is { } window && WindowCompat.GetInsetsController(window, window.DecorView) is { } controller)
        {
            controller.AppearanceLightStatusBars = false;
        }

        HandleIntercept(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        HandleIntercept(intent);
    }

    private static void HandleIntercept(Intent? intent)
    {
        var packageName = intent?.GetStringExtra(AppBlockerAccessibilityService.ExtraBlockedPackage);
        if (intent is null || string.IsNullOrEmpty(packageName))
        {
            return;
        }

        var intercept = new BlockedAppIntercept(
            packageName,
            intent.GetStringExtra(AppBlockerAccessibilityService.ExtraBlockedTargetId) ?? string.Empty,
            intent.GetStringExtra(AppBlockerAccessibilityService.ExtraBlockedTargetName) ?? packageName);

        // Czyścimy extras, żeby obrót ekranu nie wyzwolił blokady ponownie.
        intent.RemoveExtra(AppBlockerAccessibilityService.ExtraBlockedPackage);
        intent.RemoveExtra(AppBlockerAccessibilityService.ExtraBlockedTargetId);
        intent.RemoveExtra(AppBlockerAccessibilityService.ExtraBlockedTargetName);

        IPlatformApplication.Current?.Services.GetRequiredService<LockOverlayCoordinator>().TriggerIntercept(intercept);
    }
}
