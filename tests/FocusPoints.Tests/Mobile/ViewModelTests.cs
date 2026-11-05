using System.Net;
using System.Text.Json;
using FocusPoints.Mobile.Core.Services;
using FocusPoints.Mobile.Core.ViewModels;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Serialization;
using FocusPoints.Shared.Validation;
using static FocusPoints.Tests.Mobile.MobileTestHost;

namespace FocusPoints.Tests.Mobile;

public sealed class ViewModelTests : IDisposable
{
    private static readonly InlineMainThreadDispatcher Dispatcher = new();

    private readonly MobileTestHost _host = new();
    private readonly FakeNavigation _navigation = new();
    private readonly FakePlatform _platform = new();

    public void Dispose() => _host.Dispose();

    private void ReplyAction(UserStateResponse state, string message = "OK", int delta = 0) =>
        _host.Handler.Respond = _ => Task.FromResult(StubHandler.Json(new ActionResponse(state, delta, message)));

    private static TaskItem Task1(string id = "t1", bool done = false, bool project = false) => new()
    {
        Id = id,
        Title = id,
        PointsReward = 20,
        IsCompleted = done,
        IsProject = project,
        Subtasks = project ? [new SubTaskItem { Id = "s1", Title = "S" }] : [],
    };

    [Fact]
    public async Task Tasks_LoadFromState_FilterAndShowDebt()
    {
        using var sync = new SyncCoordinator(_host.Api, _host.Cache, _host.BlockState, _host.Clock);
        using var vm = new TasksViewModel(_host.Api, _host.BlockState, sync, _navigation, Dispatcher);

        Assert.False(vm.HasState);

        _host.BlockState.UpdateFromState(_host.NewState(-30, tasks: [Task1("open"), Task1("done", done: true)]));

        Assert.True(vm.HasState);
        Assert.True(vm.HasPointDebt);
        Assert.Equal(-30, vm.CurrentPoints);
        Assert.Equal(["open"], vm.Tasks.Select(t => t.Id));

        vm.Filter = TaskFilter.Done;
        Assert.Equal(["done"], vm.Tasks.Select(t => t.Id));
        vm.Filter = TaskFilter.All;
        Assert.Equal(2, vm.Tasks.Count);

        await vm.OpenCreateCommand.ExecuteAsync(null);
        Assert.Equal(["create"], _navigation.Calls);
    }

    [Fact]
    public async Task Tasks_Complete_UpdatesBalance_AndShowsMessage()
    {
        await _host.SignInAsync();
        using var sync = new SyncCoordinator(_host.Api, _host.Cache, _host.BlockState, _host.Clock);
        using var vm = new TasksViewModel(_host.Api, _host.BlockState, sync, _navigation, Dispatcher);
        ReplyAction(_host.NewState(20), "Ukończono: t1", 20);

        await vm.CompleteTaskAsync(Task1());

        Assert.Equal(20, vm.CurrentPoints);
        Assert.Equal("Ukończono: t1", vm.StatusMessage);
    }

    [Fact]
    public async Task Tasks_LastSubtask_CallsSubtaskEndpoint_AndShowsBonus()
    {
        await _host.SignInAsync();
        using var sync = new SyncCoordinator(_host.Api, _host.Cache, _host.BlockState, _host.Clock);
        using var vm = new TasksViewModel(_host.Api, _host.BlockState, sync, _navigation, Dispatcher);
        ReplyAction(_host.NewState(38), "Projekt ukończony! +8 pkt premii", 18);
        var project = Task1("p1", project: true);

        await vm.CompleteSubtaskAsync(project, project.Subtasks[0]);

        Assert.Equal("/api/tasks/p1/subtasks/s1/complete", _host.Handler.Requests[0].Path);
        Assert.Contains("premii", vm.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Tasks_Delete_AsksFirst()
    {
        await _host.SignInAsync();
        using var sync = new SyncCoordinator(_host.Api, _host.Cache, _host.BlockState, _host.Clock);
        using var vm = new TasksViewModel(_host.Api, _host.BlockState, sync, _navigation, Dispatcher);
        ReplyAction(_host.NewState());

        _navigation.ConfirmResult = false;
        await vm.DeleteTaskAsync(Task1());
        Assert.Empty(_host.Handler.Requests);

        _navigation.ConfirmResult = true;
        await vm.DeleteTaskAsync(Task1());
        Assert.Equal(HttpMethod.Delete, Assert.Single(_host.Handler.Requests).Method);
    }

    private CreateTaskViewModel NewForm(string title = "Zadanie") => new(_host.Api, _navigation) { Title = title };

    [Fact]
    public void Create_TimeBasedPreview_And_ProjectBonus()
    {
        var vm = NewForm();
        vm.Mode = PointsAllocationMode.TimeBased;
        vm.Minutes = 30;
        Assert.Equal(20, vm.TimeBasedPreview);
        Assert.Equal(20, vm.RewardPreview);
        Assert.Equal(10, vm.PenaltyPreview);

        var first = vm.AddSubtask();
        first.Value = 10;
        var second = vm.AddSubtask();
        second.Unit = SubtaskUnit.Minutes;
        second.Value = 30;

        Assert.Equal(30, vm.RewardPreview);
        Assert.Equal(8, vm.BonusPreview);
    }

    [Theory]
    [InlineData(PointsAllocationMode.Manual, 0, 30, true)]
    [InlineData(PointsAllocationMode.Manual, 1, 30, false)]
    [InlineData(PointsAllocationMode.Manual, 200, 30, false)]
    [InlineData(PointsAllocationMode.Manual, 201, 30, true)]
    [InlineData(PointsAllocationMode.TimeBased, 10, 4, true)]
    [InlineData(PointsAllocationMode.TimeBased, 10, 5, false)]
    [InlineData(PointsAllocationMode.TimeBased, 10, 480, false)]
    [InlineData(PointsAllocationMode.TimeBased, 10, 481, true)]
    [InlineData(PointsAllocationMode.AiEstimated, 10, 30, true)]
    public void Create_ValidatesLimits(PointsAllocationMode mode, int points, int minutes, bool hasError)
    {
        var vm = NewForm();
        vm.Mode = mode;
        vm.ManualPoints = points;
        vm.Minutes = minutes;

        Assert.Equal(hasError, vm.Validate() is not null);
    }

    [Fact]
    public void Create_ValidatesTitleSubtasksAndPenalty()
    {
        Assert.NotNull(NewForm("   ").Validate());

        var vm = NewForm();
        var draft = vm.AddSubtask();
        Assert.NotNull(vm.Validate());
        draft.Title = "Krok";
        Assert.Null(vm.Validate());
        draft.Unit = SubtaskUnit.Minutes;
        draft.Value = 183;
        Assert.NotNull(vm.Validate());
        draft.Value = 182;
        Assert.Null(vm.Validate());

        vm.IsPenaltyEnabled = true;
        vm.PenaltyPoints = 201;
        Assert.NotNull(vm.Validate());
    }

    [Fact]
    public async Task Create_Estimate_FillsDraftSubtasks_AndClearsOnTitleChange()
    {
        await _host.SignInAsync();
        var vm = NewForm();
        vm.Mode = PointsAllocationMode.AiEstimated;
        vm.SplitIntoSubtasks = true;
        _host.Handler.Respond = _ => Task.FromResult(StubHandler.Json(new TaskEstimationResult(
            36, 53, TaskDifficulty.Medium, "Raport", [new("Przygotowanie", 10, 7), new("Realizacja", 33, 22), new("Weryfikacja", 10, 7)], "HeuristicLocal")));

        await vm.EstimateCommand.ExecuteAsync(null);

        Assert.Equal(3, vm.DraftSubtasks.Count);
        Assert.All(vm.DraftSubtasks, draft => Assert.Equal(SubtaskUnit.Minutes, draft.Unit));
        Assert.NotNull(vm.Estimate);
        Assert.Contains("\"splitIntoSubtasks\":true", _host.Handler.Requests[0].Body, StringComparison.Ordinal);

        vm.Title = "Inny tytuł";
        Assert.Null(vm.Estimate);
    }

    [Fact]
    public async Task Create_Estimate_RequiresTitle()
    {
        var vm = NewForm("  ");
        await vm.EstimateCommand.ExecuteAsync(null);
        Assert.NotNull(vm.ErrorMessage);
        Assert.Empty(_host.Handler.Requests);
    }

    [Fact]
    public void Create_Request_SendsNoClientPointsForAiOrMinutesMode()
    {
        var ai = NewForm();
        ai.Mode = PointsAllocationMode.AiEstimated;
        ai.ManualPoints = 200;
        Assert.Null(ai.BuildRequest().PointsReward);

        var time = NewForm();
        time.Mode = PointsAllocationMode.TimeBased;
        time.Minutes = 30;
        Assert.Equal(30, time.BuildRequest().EstimatedMinutes);
        Assert.Null(time.BuildRequest().PointsReward);

        var recurring = NewForm();
        recurring.IsRecurringDaily = true;
        recurring.DueDateLocal = new DateOnly(2026, 11, 9);
        Assert.Null(recurring.BuildRequest().DueDateLocal);
    }

    [Fact]
    public async Task Create_Save_PostsAndClosesModal_ButNotWhenInvalid()
    {
        await _host.SignInAsync();
        ReplyAction(_host.NewState());
        var vm = NewForm();

        vm.ManualPoints = 0;
        await vm.SaveCommand.ExecuteAsync(null);
        Assert.Empty(_host.Handler.Requests);
        Assert.Empty(_navigation.Calls);
        Assert.NotNull(vm.ErrorMessage);

        vm.ManualPoints = 25;
        await vm.SaveCommand.ExecuteAsync(null);

        var body = JsonSerializer.Deserialize<CreateTaskRequest>(Assert.Single(_host.Handler.Requests).Body!, FocusJson.Options)!;
        Assert.Equal(25, body.PointsReward);
        Assert.Equal(["close"], _navigation.Calls);
        Assert.Equal(string.Empty, vm.Title);
    }

    private ShopViewModel NewShop() => new(_host.Api, _host.BlockState, _platform, Dispatcher);

    [Fact]
    public void Shop_BlocksPurchases_ForDebtMissingPointsAndBadMinutes()
    {
        using var vm = NewShop();
        _host.BlockState.UpdateFromState(_host.NewState(9));
        Assert.Equal("Brakuje 1 pkt.", vm.PurchaseBlocker(5));
        Assert.Null(vm.PurchaseBlocker(4));
        Assert.NotNull(vm.PurchaseBlocker(0));
        Assert.NotNull(vm.PurchaseBlocker(121));
        Assert.NotNull(vm.PurchaseBlocker(null));

        _host.BlockState.UpdateFromState(_host.NewState(-5));
        Assert.Contains("dług", vm.PurchaseBlocker(1), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Shop_Buy_SendsSelectedTarget_AndUpdatesBalance()
    {
        await _host.SignInAsync();
        using var vm = NewShop();
        var target = new BlockedTarget { Id = "t1", Name = "YouTube", IsEnabled = true };
        _host.BlockState.UpdateFromState(_host.NewState(20, targets: [target]));
        vm.SelectedTargetId = "t1";
        ReplyAction(_host.NewState(10, targets: [target]), "Kupiono", -10);

        await vm.BuyAsync(5);

        Assert.Contains("\"targetId\":\"t1\"", _host.Handler.Requests[0].Body, StringComparison.Ordinal);
        Assert.Equal(10, vm.CurrentPoints);
        Assert.Equal("Kupiono", vm.StatusMessage);
    }

    [Fact]
    public void Shop_Options_SkipDisabled_AndFallBackToGlobal()
    {
        using var vm = NewShop();
        var on = new BlockedTarget { Id = "on", Name = "A", IsEnabled = true };
        var off = new BlockedTarget { Id = "off", Name = "B", IsEnabled = false };
        _host.BlockState.UpdateFromState(_host.NewState(targets: [on, off]));
        Assert.Equal(["global", "on"], vm.Options.Select(o => o.Id));

        vm.SelectedTargetId = "on";
        _host.BlockState.UpdateFromState(_host.NewState(targets: [off]));
        Assert.Equal("global", vm.SelectedTargetId);
    }

    [Fact]
    public void Shop_Countdown_UsesServerClock_AndDropsExpired()
    {
        using var vm = NewShop();
        var now = _host.Clock.GetUtcNow().UtcDateTime;
        var target = new BlockedTarget { Id = "t1", Name = "YouTube", AndroidPackageName = "com.yt", IsEnabled = true };
        _host.BlockState.UpdateFromState(_host.NewState(targets: [target], unlocks: [new UnlockSession { Id = "u", TargetId = "t1", ExpiresAtUtc = now.AddSeconds(65) }]));

        var row = Assert.Single(vm.ActiveUnlocks);
        Assert.Equal("1:05", row.Remaining);
        Assert.Equal("com.yt", row.AndroidPackageName);

        _host.Clock.Advance(TimeSpan.FromSeconds(66));
        vm.Tick();
        Assert.Empty(vm.ActiveUnlocks);
    }

    [Fact]
    public void Shop_Tick_DoesNotNotify_WhenNothingChanged()
    {
        using var vm = NewShop();
        _host.BlockState.UpdateFromState(_host.NewState());
        var changes = 0;
        vm.PropertyChanged += (_, _) => changes++;

        vm.Tick();
        vm.Tick();

        Assert.Equal(0, changes);
    }

    [Fact]
    public void Shop_Tick_Notifies_WhenCountdownMoves()
    {
        using var vm = NewShop();
        var now = _host.Clock.GetUtcNow().UtcDateTime;
        _host.BlockState.UpdateFromState(_host.NewState(unlocks: [new UnlockSession { Id = "u", TargetId = "global", ExpiresAtUtc = now.AddMinutes(5) }]));
        var changes = 0;
        vm.PropertyChanged += (_, _) => changes++;

        vm.Tick();
        Assert.Equal(0, changes);

        _host.Clock.Advance(TimeSpan.FromSeconds(1));
        vm.Tick();
        Assert.Equal(1, changes);
        Assert.Equal("4:59", Assert.Single(vm.ActiveUnlocks).Remaining);
    }

    [Theory]
    [InlineData(-5, "0:00")]
    [InlineData(0.5, "0:01")]
    [InlineData(65, "1:05")]
    [InlineData(3725, "1:02:05")]
    public void Shop_FormatsRemaining(double seconds, string expected) =>
        Assert.Equal(expected, ShopViewModel.FormatRemaining(TimeSpan.FromSeconds(seconds)));

    private TargetsViewModel NewTargets() => new(_host.Api, _host.BlockState, _platform, _navigation, Dispatcher);

    [Fact]
    public void Targets_HidePresetsAlreadyAdded_AndFilterApps()
    {
        using var vm = NewTargets();
        Assert.Equal(TargetPresets.All.Count, vm.AvailablePresets.Count);

        _host.BlockState.UpdateFromState(_host.NewState(targets: [new BlockedTarget { Id = "t", Name = "youtube" }]));
        Assert.DoesNotContain(vm.AvailablePresets, preset => preset.Name == "YouTube");

        _platform.Apps = [new("com.android.chrome", "Chrome"), new("com.google.android.deskclock", "Zegar")];
        vm.LoadInstalledApps();
        Assert.Equal(2, vm.FilteredApps.Count);
        vm.SearchText = "chr";
        Assert.Equal("Chrome", Assert.Single(vm.FilteredApps).Label);
        vm.SearchText = "deskclock";
        Assert.Equal("Zegar", Assert.Single(vm.FilteredApps).Label);
    }

    [Fact]
    public async Task Targets_AddApp_SendsPackageAndDomains_AndClearsForm()
    {
        await _host.SignInAsync();
        using var vm = NewTargets();
        await vm.AddSelectedAppCommand.ExecuteAsync(null);
        Assert.NotNull(vm.ErrorMessage);
        Assert.Empty(_host.Handler.Requests);

        ReplyAction(_host.NewState(), "Dodano");
        vm.SelectedApp = new InstalledAppOption("com.android.chrome", "Chrome");
        vm.Domains = "a.com, b.com";

        await vm.AddSelectedAppCommand.ExecuteAsync(null);

        var body = JsonSerializer.Deserialize<CreateBlockedTargetRequest>(Assert.Single(_host.Handler.Requests).Body!, FocusJson.Options)!;
        Assert.Equal("com.android.chrome", body.AndroidPackageName);
        Assert.Equal(["a.com", "b.com"], body.Domains);
        Assert.Null(vm.SelectedApp);
        Assert.Equal(string.Empty, vm.Domains);
    }

    [Fact]
    public async Task Targets_ToggleAndDelete_CallApi()
    {
        await _host.SignInAsync();
        using var vm = NewTargets();
        ReplyAction(_host.NewState());
        var target = new BlockedTarget { Id = "t1", Name = "A" };

        await vm.SetEnabledAsync(target, false);
        Assert.Contains("\"isEnabled\":false", _host.Handler.Requests[0].Body, StringComparison.Ordinal);

        await vm.DeleteAsync(target);
        Assert.Equal(HttpMethod.Delete, _host.Handler.Requests[1].Method);
    }

    [Fact]
    public async Task BlockAll_AsksFirst_AndCanBeRefused()
    {
        await _host.SignInAsync();
        using var vm = NewTargets();
        var enabled = _host.NewState();
        enabled.Profile.BlockAllApps = true;
        ReplyAction(enabled);

        _navigation.ConfirmResult = false;
        await vm.SetBlockAllAppsAsync(true);
        Assert.Empty(_host.Handler.Requests);
        Assert.False(vm.BlockAllApps);

        _navigation.ConfirmResult = true;
        await vm.SetBlockAllAppsAsync(true);

        var sent = JsonSerializer.Deserialize<UpdateSettingsRequest>(Assert.Single(_host.Handler.Requests).Body!, FocusJson.Options)!;
        Assert.True(sent.BlockAllApps);
        Assert.Null(sent.AllowedAndroidPackages);
        Assert.True(vm.BlockAllApps);
    }

    [Fact]
    public async Task BlockAll_TurningOff_DoesNotAsk()
    {
        await _host.SignInAsync();
        var enabled = _host.NewState();
        enabled.Profile.BlockAllApps = true;
        _host.BlockState.UpdateFromState(enabled);
        using var vm = NewTargets();
        ReplyAction(_host.NewState());
        _navigation.ConfirmResult = false;

        await vm.SetBlockAllAppsAsync(false);

        Assert.Single(_host.Handler.Requests);
        Assert.False(vm.BlockAllApps);
    }

    [Fact]
    public async Task AllowedApps_AreSavedInOrder_WithoutLosingQuickClicks()
    {
        await _host.SignInAsync();
        using var vm = NewTargets();
        var release = new TaskCompletionSource();
        _host.Handler.Respond = async request =>
        {
            await release.Task;
            var body = JsonSerializer.Deserialize<UpdateSettingsRequest>(await request.Content!.ReadAsStringAsync(), FocusJson.Options)!;
            var state = _host.NewState();
            state.Profile.AllowedAndroidPackages = body.AllowedAndroidPackages ?? [];
            return StubHandler.Json(new ActionResponse(state, 0, "OK"));
        };

        var first = vm.SetAppBlockedAsync("com.a", false);
        await vm.SetAppBlockedAsync("com.b", false);
        Assert.False(vm.IsAppBlocked("com.a"));
        Assert.False(vm.IsAppBlocked("com.b"));
        Assert.True(vm.IsAppBlocked("com.c"));

        release.SetResult();
        await first;

        Assert.Equal(2, _host.Handler.Requests.Count);
        Assert.Equal(["com.a", "com.b"], _host.BlockState.LatestState!.Profile.AllowedAndroidPackages);
        Assert.False(vm.IsAppBlocked("com.b"));
    }

    [Fact]
    public async Task AllowedApps_ReturnToServerState_AfterFailedSave()
    {
        await _host.SignInAsync();
        using var vm = NewTargets();
        _host.Handler.Respond = _ => throw new HttpRequestException("offline");

        await vm.SetAppBlockedAsync("com.a", false);

        Assert.Contains("Brak połączenia", vm.ErrorMessage, StringComparison.Ordinal);
        Assert.True(vm.IsAppBlocked("com.a"));
    }

    [Fact]
    public void BatteryWarning_OnlyWhenAppsAreBlockedAndBatteryIsRestricted()
    {
        var state = _host.NewState();
        _platform.BatteryUnrestricted = false;
        Assert.False(BlockerStatus.ShouldWarnBattery(state, _platform));
        Assert.False(BlockerStatus.ShouldWarnBattery(null, _platform));

        state.Profile.BlockAllApps = true;
        Assert.True(BlockerStatus.ShouldWarnBattery(state, _platform));

        _platform.BatteryUnrestricted = true;
        Assert.False(BlockerStatus.ShouldWarnBattery(state, _platform));
    }

    [Fact]
    public void BlockerStatus_WarnsInBlockAllMode()
    {
        _platform.AccessibilityEnabled = false;
        var state = _host.NewState();
        state.Profile.BlockAllApps = true;
        Assert.True(BlockerStatus.ShouldWarn(state, _platform));
    }

    [Fact]
    public void Presets_AreValidForTheServer()
    {
        foreach (var preset in TargetPresets.All)
        {
            Assert.Equal(preset.AndroidPackageName, TargetValidator.NormalizePackage(preset.AndroidPackageName));
            Assert.Equal(preset.Domains, TargetValidator.NormalizeDomains(preset.Domains));
        }
    }

    [Fact]
    public async Task History_LoadsEntries_AndShowsErrors()
    {
        await _host.SignInAsync();
        var vm = new HistoryViewModel(_host.Api);
        _host.Handler.Respond = _ => Task.FromResult(StubHandler.Json(new HistoryResponse([new LedgerEntry { Id = "l", Type = LedgerEntryType.Penalty }])));

        await vm.LoadCommand.ExecuteAsync(null);
        Assert.Equal("/api/history?days=7", _host.Handler.Requests[0].Path);
        Assert.Equal("💀", HistoryViewModel.IconFor(Assert.Single(vm.Entries).Type));

        _host.Handler.Respond = _ => throw new HttpRequestException("offline");
        await vm.LoadCommand.ExecuteAsync(null);
        Assert.NotNull(vm.ErrorMessage);
    }

    [Fact]
    public async Task Settings_ShowsBlockerStatus_Connection_AndAccount()
    {
        using var vm = new SettingsViewModel(_host.Api, _host.BlockState, _platform, _navigation, Dispatcher);
        _platform.AccessibilityEnabled = false;
        await vm.OnAppearingAsync();
        Assert.False(vm.IsBlockerEnabled);
        Assert.False(vm.IsLoggedIn);
        Assert.Equal("http://api.test/api", vm.ApiBaseUrl);

        _host.Handler.Respond = _ => Task.FromResult(StubHandler.Json(new HealthResponse("ok", "InMemory", "ok", "LocalDev", "HeuristicLocal", false, Start.UtcDateTime, "1")));
        await vm.CheckConnectionCommand.ExecuteAsync(null);
        Assert.Contains("InMemory", vm.HealthStatus, StringComparison.Ordinal);

        _host.Handler.Respond = request => Task.FromResult(request.RequestUri!.AbsolutePath.EndsWith("/dev/login", StringComparison.Ordinal)
            ? StubHandler.Json(new DevLoginResponse("tok", "dev_1", "a@b.c", Start.UtcDateTime.AddDays(30)))
            : StubHandler.Json(_host.NewState()));
        vm.Email = "a@b.c";
        await vm.LoginCommand.ExecuteAsync(null);
        Assert.True(vm.IsLoggedIn);
        Assert.Equal("a@b.c", vm.UserEmail);

        await vm.LogoutCommand.ExecuteAsync(null);
        Assert.False(vm.IsLoggedIn);
        Assert.Null(_host.BlockState.LatestState);
    }

    [Fact]
    public async Task Settings_ChangesMode_OnlyWhenDifferent_AndReportsFailures()
    {
        await _host.SignInAsync();
        using var vm = new SettingsViewModel(_host.Api, _host.BlockState, _platform, _navigation, Dispatcher);

        await vm.SetRolloverModeAsync(RolloverMode.DailyReset);
        Assert.Empty(_host.Handler.Requests);

        _host.Handler.Respond = _ => Task.FromResult(StubHandler.Error(HttpStatusCode.BadRequest, ErrorCodes.ValidationFailed, "Błąd."));
        await vm.SetRolloverModeAsync(RolloverMode.WeekendHalfBank);
        Assert.Equal("Błąd.", vm.ErrorMessage);
    }

    [Fact]
    public void BlockerStatus_WarnsOnlyWithEnabledAppTargetAndDisabledService()
    {
        var app = new BlockedTarget { AndroidPackageName = "com.yt", IsEnabled = true };
        var site = new BlockedTarget { Domains = ["x.com"], IsEnabled = true };
        var off = new BlockedTarget { AndroidPackageName = "com.yt", IsEnabled = false };

        _platform.AccessibilityEnabled = false;
        Assert.True(BlockerStatus.ShouldWarn(_host.NewState(targets: [app]), _platform));
        Assert.False(BlockerStatus.ShouldWarn(_host.NewState(targets: [site, off]), _platform));
        Assert.False(BlockerStatus.ShouldWarn(null, _platform));

        _platform.AccessibilityEnabled = true;
        Assert.False(BlockerStatus.ShouldWarn(_host.NewState(targets: [app]), _platform));
    }
}
