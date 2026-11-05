using FocusPoints.Api.Functions;
using FocusPoints.Shared;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Services;
using FocusPoints.Tests.Api;

namespace FocusPoints.Tests;

public class BlockAllAppsTests
{
    private static readonly DateTime Now = new(2026, 11, 4, 18, 0, 0, DateTimeKind.Utc);

    private static UserStateResponse State(bool blockAll, string[]? allowed = null, BlockedTarget[]? targets = null, UnlockSession[]? unlocks = null) => new(
        new UserProfile { BlockAllApps = blockAll, AllowedAndroidPackages = [.. allowed ?? []] },
        [],
        [.. targets ?? []],
        [.. unlocks ?? []],
        Now,
        DateOnly.FromDateTime(Now),
        false);

    private static UnlockSession Session(string targetId, DateTime expires) => new() { TargetId = targetId, ExpiresAtUtc = expires };

    [Fact]
    public void ModeOff_OnlyExplicitTargetsAreBlocked()
    {
        Assert.False(BlockEvaluator.IsPackageBlocked("com.inna", State(false), Now));
    }

    [Fact]
    public void ModeOn_BlocksUnlistedApp_WithGlobalTarget()
    {
        Assert.True(BlockEvaluator.TryFindBlockedPackage("com.inna", State(true), Now, out var target));
        Assert.Equal(FocusConstants.GlobalTargetId, target!.Id);
        Assert.Equal("com.inna", target.AndroidPackageName);
    }

    [Fact]
    public void ModeOn_AllowedAppIsNotBlocked_IgnoringCase()
    {
        Assert.False(BlockEvaluator.IsPackageBlocked("com.Bank", State(true, ["com.bank"]), Now));
    }

    [Fact]
    public void GlobalUnlock_OpensEverything_UntilItExpires()
    {
        var state = State(true, unlocks: [Session(FocusConstants.GlobalTargetId, Now.AddMinutes(5))]);

        Assert.False(BlockEvaluator.IsPackageBlocked("com.inna", state, Now));
        Assert.True(BlockEvaluator.IsPackageBlocked("com.inna", state, Now.AddMinutes(6)));
    }

    [Fact]
    public void ExplicitTarget_KeepsPriority_InBothDirections()
    {
        var target = new BlockedTarget { Id = "t1", Name = "X", AndroidPackageName = "com.x", IsEnabled = true };

        Assert.True(BlockEvaluator.TryFindBlockedPackage("com.x", State(true, ["com.x"], [target]), Now, out var found));
        Assert.Equal("t1", found!.Id);

        var unlocked = State(true, targets: [target], unlocks: [Session("t1", Now.AddMinutes(5))]);
        Assert.False(BlockEvaluator.IsPackageBlocked("com.x", unlocked, Now));
    }

    [Fact]
    public void DisabledExplicitTarget_FallsBackToTheMode()
    {
        var target = new BlockedTarget { Id = "t1", AndroidPackageName = "com.x", IsEnabled = false };
        Assert.True(BlockEvaluator.TryFindBlockedPackage("com.x", State(true, targets: [target]), Now, out var found));
        Assert.Equal(FocusConstants.GlobalTargetId, found!.Id);
    }

    [Fact]
    public async Task Settings_SaveModeAndList_NormalizingDuplicates()
    {
        using var host = new FunctionTestHost();
        var functions = new StateFunctions(host.Users, host.Workspace, host.Repository, host.Clock);

        var response = FunctionTestHost.Read<ActionResponse>(await functions.UpdateSettings(
            FunctionTestHost.Request("""{"blockAllApps":true,"allowedAndroidPackages":["com.bank"," com.bank ","com.maps"]}"""),
            CancellationToken.None));

        Assert.True(response.State.Profile.BlockAllApps);
        Assert.Equal(["com.bank", "com.maps"], response.State.Profile.AllowedAndroidPackages);

        var unchanged = FunctionTestHost.Read<ActionResponse>(await functions.UpdateSettings(
            FunctionTestHost.Request("""{"allowNegativeBalance":false}"""),
            CancellationToken.None));
        Assert.True(unchanged.State.Profile.BlockAllApps);
        Assert.Equal(2, unchanged.State.Profile.AllowedAndroidPackages.Count);
    }

    [Theory]
    [InlineData("""{"allowedAndroidPackages":["bez_kropki"]}""", ErrorCodes.ValidationFailed)]
    [InlineData("""{"allowedAndroidPackages":[""]}""", ErrorCodes.ValidationFailed)]
    public async Task Settings_RejectInvalidPackages(string body, string code)
    {
        using var host = new FunctionTestHost();
        var functions = new StateFunctions(host.Users, host.Workspace, host.Repository, host.Clock);

        var ex = await Assert.ThrowsAsync<FocusDomainException>(() => functions.UpdateSettings(FunctionTestHost.Request(body), CancellationToken.None));

        Assert.Equal(code, ex.ErrorCode);
    }

    [Fact]
    public void AllowedList_HasALimit()
    {
        var packages = Enumerable.Range(0, FocusConstants.MaxAllowedPackages + 1).Select(i => $"com.app{i}");
        var ex = Assert.Throws<FocusDomainException>(() => FocusPoints.Shared.Validation.TargetValidator.NormalizeAllowedPackages(packages));
        Assert.Equal(ErrorCodes.LimitExceeded, ex.ErrorCode);
    }
}
