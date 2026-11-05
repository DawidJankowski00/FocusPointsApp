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
    private readonly IServiceProvider _services;
    private readonly TabBar _tabs = new();

    public AppShell(IServiceProvider services)
    {
        _coordinator = services.GetRequiredService<LockOverlayCoordinator>();
        _lockViewModel = services.GetRequiredService<LockOverlayViewModel>();
        _lockPage = services.GetRequiredService<LockOverlayPage>();
        _platform = services.GetRequiredService<IPlatformBlockerService>();
        _services = services;

        SetBackgroundColor(this, UiTheme.Background);
        SetForegroundColor(this, UiTheme.Text);
        SetTitleColor(this, UiTheme.Text);
        SetTabBarBackgroundColor(this, UiTheme.CardBackground);
        SetTabBarTitleColor(this, UiTheme.AccentText);
        SetTabBarUnselectedColor(this, UiTheme.MutedText);
        SetUnselectedColor(this, UiTheme.MutedText);

        _tabs.Items.Add(Tab("Zadania", "tasks", services.GetRequiredService<TasksPage>()));
        _tabs.Items.Add(Tab("Sklep", "shop", services.GetRequiredService<ShopPage>()));
        _tabs.Items.Add(Tab("Blokady", "targets", services.GetRequiredService<TargetsPage>()));
        _tabs.Items.Add(Tab("Ustawienia", "settings", services.GetRequiredService<SettingsPage>()));
        Items.Add(_tabs);

        _coordinator.InterceptTriggered += OnInterceptTriggered;
        _lockViewModel.UnlockSucceeded += OnUnlockSucceeded;

        // Zimny start: zdarzenie mogło przyjść, zanim powstał Shell.
        Loaded += (_, _) => _ = PresentPendingInterceptAsync();
    }

    /// <summary>
    /// Strony są singletonami i przeżywają aktywność. Bez odpięcia ich handlery zostają przy zamkniętym
    /// kontekście MAUI, a pierwszy Render po odświeżeniu stanu wywala cały proces razem z usługą blokowania.
    /// </summary>
    public void Detach()
    {
        _coordinator.InterceptTriggered -= OnInterceptTriggered;
        _lockViewModel.UnlockSucceeded -= OnUnlockSucceeded;

        foreach (var content in _tabs.Items.SelectMany(section => section.Items))
        {
            if (content.Content is Page page)
            {
                page.DisconnectHandlers();
            }

            content.Content = null;
        }

        _lockPage.DisconnectHandlers();
        _services.GetRequiredService<CreateTaskModalPage>().DisconnectHandlers();
        _services.GetRequiredService<HistoryPage>().DisconnectHandlers();
    }

    private void OnInterceptTriggered(object? sender, EventArgs e) =>
        Dispatcher.Dispatch(() => _ = PresentPendingInterceptAsync());

    private void OnUnlockSucceeded(object? sender, string packageName) =>
        Dispatcher.Dispatch(() => _ = CloseAndLaunchAsync(packageName));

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
