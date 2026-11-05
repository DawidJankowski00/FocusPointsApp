using FocusPoints.Mobile.Core.Services;
using FocusPoints.Mobile.Core.ViewModels;
using FocusPoints.Mobile.Platforms.Android.Services;
using FocusPoints.Mobile.Services;
using FocusPoints.Mobile.Views;
using FocusPoints.Mobile.Views.Components;
using Microsoft.Extensions.Logging;

namespace FocusPoints.Mobile;

public static class MauiProgram
{
#if DEBUG
    private const string DefaultApiBaseUrl = "http://10.0.2.2:7071/api";
#else
    // Adres produkcyjny powstanie przy wdrożeniu (Faza F); do tego czasu ustawia się go w Ustawieniach.
    private const string DefaultApiBaseUrl = "https://localhost/api";
#endif

    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        var services = builder.Services;
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(InMemoryBlockState.Current);
        services.AddSingleton(sp => new LocalCacheDatabase(
            Path.Combine(FileSystem.AppDataDirectory, "focuspoints_cache.db3"),
            sp.GetRequiredService<InMemoryBlockState>()));
        services.AddSingleton(_ => new HttpClient { Timeout = TimeSpan.FromSeconds(12) });
        services.AddSingleton(sp => new FocusMobileApiClient(
            sp.GetRequiredService<HttpClient>(),
            sp.GetRequiredService<LocalCacheDatabase>(),
            sp.GetRequiredService<InMemoryBlockState>(),
            sp.GetRequiredService<TimeProvider>(),
            DefaultApiBaseUrl));
        services.AddSingleton<SyncCoordinator>();
        services.AddSingleton<LockOverlayCoordinator>();
        services.AddSingleton<IPlatformBlockerService, AndroidPlatformBlockerService>();
        services.AddSingleton<INavigationService, MauiNavigationService>();
        services.AddSingleton<IMainThreadDispatcher, MauiMainThreadDispatcher>();

        services.AddSingleton<TasksViewModel>();
        services.AddSingleton<CreateTaskViewModel>();
        services.AddSingleton<ShopViewModel>();
        services.AddSingleton<TargetsViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<HistoryViewModel>();
        services.AddSingleton<LockOverlayViewModel>();

        services.AddTransient<StatusBanners>();
        services.AddSingleton<TasksPage>();
        services.AddSingleton<CreateTaskModalPage>();
        services.AddSingleton<ShopPage>();
        services.AddSingleton<TargetsPage>();
        services.AddSingleton<SettingsPage>();
        services.AddSingleton<HistoryPage>();
        services.AddSingleton<LockOverlayPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
