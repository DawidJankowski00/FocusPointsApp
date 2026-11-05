using FocusPoints.Mobile.Core.Services;

namespace FocusPoints.Mobile;

public partial class App : Application
{
    private readonly IServiceProvider _services;
    private readonly SyncCoordinator _sync;

    public App(IServiceProvider services, SyncCoordinator sync)
    {
        _services = services;
        _sync = sync;
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState) => new(new AppShell(_services));

    protected override void OnStart()
    {
        base.OnStart();
        _ = _sync.InitializeOnStartupAsync();
        _sync.StartPeriodicRefresh();
    }

    protected override void OnResume()
    {
        base.OnResume();
        _ = _sync.OnAppResumedAsync();
        _sync.StartPeriodicRefresh();
    }

    protected override void OnSleep()
    {
        base.OnSleep();
        _sync.StopPeriodicRefresh();
    }
}
