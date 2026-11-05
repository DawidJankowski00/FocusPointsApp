using System.Net;
using FocusPoints.Mobile.Core.Services;
using FocusPoints.Mobile.Core.ViewModels;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using static FocusPoints.Tests.Mobile.MobileTestHost;

namespace FocusPoints.Tests.Mobile;

public sealed class LockOverlayViewModelTests : IDisposable
{
    private static readonly BlockedAppIntercept Intercept = new("com.google.android.youtube", "t1", "YouTube");

    private readonly MobileTestHost _host = new();
    private readonly FakeNavigation _navigation = new();
    private readonly FakePlatform _platform = new();
    private readonly LockOverlayViewModel _viewModel;

    public LockOverlayViewModelTests() =>
        _viewModel = new LockOverlayViewModel(_host.Api, _host.BlockState, _navigation, _platform, new InlineMainThreadDispatcher());

    public void Dispose()
    {
        _viewModel.Dispose();
        _host.Dispose();
    }

    private void GivenPoints(int points) => _host.BlockState.UpdateFromState(_host.NewState(points));

    [Fact]
    public void Configure_SetsNameTargetAndPoints()
    {
        GivenPoints(25);

        _viewModel.Configure(Intercept);

        Assert.Equal("YouTube", _viewModel.BlockedAppName);
        Assert.Equal("t1", _viewModel.TargetId);
        Assert.Equal(25, _viewModel.CurrentPoints);
        Assert.True(_viewModel.CanBuy(5));
        Assert.False(_viewModel.CanBuy(15));
    }

    [Fact]
    public async Task Buying_RaisesUnlockSucceeded_WithPackage()
    {
        GivenPoints(20);
        await _host.SignInAsync();
        _viewModel.Configure(Intercept);
        _host.Handler.Respond = _ => Task.FromResult(StubHandler.Json(new ActionResponse(_host.NewState(10), -10, "OK")));
        string? unlocked = null;
        _viewModel.UnlockSucceeded += (_, package) => unlocked = package;

        await _viewModel.Buy5MinutesCommand.ExecuteAsync(null);

        Assert.Equal("com.google.android.youtube", unlocked);
        Assert.Equal(10, _viewModel.CurrentPoints);
        Assert.Contains("\"minutes\":5", _host.Handler.Requests[0].Body, StringComparison.Ordinal);
        Assert.Contains("\"targetId\":\"t1\"", _host.Handler.Requests[0].Body, StringComparison.Ordinal);
    }

    [Fact]
    public void Debt_DisablesPurchases()
    {
        GivenPoints(-30);
        _viewModel.Configure(Intercept);

        Assert.True(_viewModel.HasPointDebt);
        Assert.False(_viewModel.CanBuy(5));
    }

    [Fact]
    public async Task ApiError_ShowsMessage_AndDoesNotUnlock()
    {
        GivenPoints(20);
        await _host.SignInAsync();
        _viewModel.Configure(Intercept);
        _host.Handler.Respond = _ => Task.FromResult(StubHandler.Error(HttpStatusCode.Conflict, ErrorCodes.PointDebtActive, "Dług."));
        var unlocked = false;
        _viewModel.UnlockSucceeded += (_, _) => unlocked = true;

        await _viewModel.Buy15MinutesCommand.ExecuteAsync(null);

        Assert.False(unlocked);
        Assert.Equal("Dług.", _viewModel.ErrorMessage);
    }

    [Fact]
    public async Task NoNetwork_ShowsMessage_WithoutThrowing()
    {
        GivenPoints(100);
        await _host.SignInAsync();
        _viewModel.Configure(Intercept);
        _host.Handler.Respond = _ => throw new HttpRequestException("offline");

        await _viewModel.Buy30MinutesCommand.ExecuteAsync(null);

        Assert.Contains("Brak połączenia", _viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Navigation_GoesToTasksAndHome()
    {
        await _viewModel.GoToTasksCommand.ExecuteAsync(null);
        _viewModel.GoToHomeScreenCommand.Execute(null);

        Assert.Equal(["tasks"], _navigation.Calls);
        Assert.Equal(["home"], _platform.Calls);
    }

    [Fact]
    public void Coordinator_KeepsPendingIntercept_ForColdStart()
    {
        var coordinator = new LockOverlayCoordinator();
        var raised = 0;
        coordinator.InterceptTriggered += (_, _) => raised++;

        coordinator.TriggerIntercept(Intercept);

        Assert.Equal(1, raised);
        Assert.Equal(Intercept, coordinator.TakePendingIntercept());
        Assert.Null(coordinator.TakePendingIntercept());
    }
}
