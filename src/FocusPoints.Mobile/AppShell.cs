using FocusPoints.Mobile.Core.Services;
using FocusPoints.Mobile.Core.ViewModels;
using FocusPoints.Mobile.Views;
using FocusPoints.Mobile.Views.Components;

namespace FocusPoints.Mobile;

public sealed class AppShell : Shell
{
    private readonly LockOverlayCoordinator _coordinator;
    private readonly LockOverlayViewModel _lockViewModel;
    private readonly LockOverlayPage _lockPage;
    private readonly IPlatformBlockerService _platform;

    public AppShell(IServiceProvider services)
    {
        _coordinator = services.GetRequiredService<LockOverlayCoordinator>();
        _lockViewModel = services.GetRequiredService<LockOverlayViewModel>();
        _lockPage = services.GetRequiredService<LockOverlayPage>();
        _platform = services.GetRequiredService<IPlatformBlockerService>();

        SetBackgroundColor(this, UiTheme.Background);
        SetForegroundColor(this, UiTheme.Text);
        SetTitleColor(this, UiTheme.Text);
        SetTabBarBackgroundColor(this, UiTheme.CardBackground);
        SetTabBarTitleColor(this, UiTheme.AccentText);
        SetTabBarUnselectedColor(this, UiTheme.MutedText);
        SetUnselectedColor(this, UiTheme.MutedText);

        var tabs = new TabBar();
        tabs.Items.Add(Tab("Zadania", "tasks", services.GetRequiredService<TasksPage>()));
        tabs.Items.Add(Tab("Sklep", "shop", services.GetRequiredService<ShopPage>()));
        tabs.Items.Add(Tab("Blokady", "targets", services.GetRequiredService<TargetsPage>()));
        tabs.Items.Add(Tab("Ustawienia", "settings", services.GetRequiredService<SettingsPage>()));
        Items.Add(tabs);

        _coordinator.InterceptTriggered += (_, _) => Dispatcher.Dispatch(() => _ = PresentPendingInterceptAsync());
        _lockViewModel.UnlockSucceeded += (_, packageName) => Dispatcher.Dispatch(() => _ = CloseAndLaunchAsync(packageName));

        // Zimny start: zdarzenie mogło przyjść, zanim powstał Shell.
        Loaded += (_, _) => _ = PresentPendingInterceptAsync();
    }

    private static ShellContent Tab(string title, string route, ContentPage page)
    {
        // Tytuł jest w treści ekranu; pasek nawigacji został tylko na podstronach z przyciskiem Wstecz.
        SetNavBarIsVisible(page, false);
        return new ShellContent { Title = title, Route = route, Content = page };
    }

    private async Task PresentPendingInterceptAsync()
    {
        if (_coordinator.TakePendingIntercept() is not { } intercept)
        {
            return;
        }

        _lockViewModel.Configure(intercept);
        if (!Navigation.ModalStack.Contains(_lockPage))
        {
            await Navigation.PushModalAsync(_lockPage, animated: false);
        }
    }

    private async Task CloseAndLaunchAsync(string packageName)
    {
        if (Navigation.ModalStack.Contains(_lockPage))
        {
            await Navigation.PopModalAsync(animated: false);
        }

        _platform.TryLaunchPackage(packageName);
    }
}
