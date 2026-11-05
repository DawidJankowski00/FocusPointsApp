using FocusPoints.Shared;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Services;
using FocusPoints.Shared.Validation;

namespace FocusPoints.Tests;

public class UnlockAndBlockingTests
{
    private static readonly DateTime Now = new(2026, 11, 4, 18, 0, 0, DateTimeKind.Utc);

    private static BlockedTarget YouTube(bool enabled = true) => new()
    {
        Id = "t1",
        UserId = "u1",
        Name = "YouTube",
        AndroidPackageName = "com.google.android.youtube",
        Domains = ["youtube.com"],
        IsEnabled = enabled,
    };

    private static UserAggregate Aggregate(int points, params BlockedTarget[] targets) => new()
    {
        Profile = new UserProfile { UserId = "u1", CurrentPoints = points },
        BlockedTargets = [.. targets],
    };

    private static void AssertError(string code, Action action) =>
        Assert.Equal(code, Assert.Throws<FocusDomainException>(action).ErrorCode);

    private static UserStateResponse State(List<BlockedTarget> targets, List<UnlockSession> unlocks) =>
        new(new UserProfile(), [], targets, unlocks, Now, DateOnly.FromDateTime(Now), false);

    [Fact]
    public void Purchase_CreatesSession_FromServerClock()
    {
        var aggregate = Aggregate(40, YouTube());

        var result = PointsLedgerService.PurchaseUnlock(aggregate, "t1", 15, Now);

        Assert.Equal(10, aggregate.Profile.CurrentPoints);
        var session = Assert.Single(aggregate.UnlockSessions);
        Assert.Equal(Now.AddMinutes(15), session.ExpiresAtUtc);
        Assert.Equal(30, session.PointsSpent);
        Assert.Equal(604800 + 900, session.Ttl);
        Assert.Equal(-30, result.PointsDelta);
        Assert.Equal(LedgerEntryType.UnlockPurchased, Assert.Single(result.NewLedgerEntries).Type);
        Assert.Contains(session, result.ChangedUnlocks);
    }

    [Fact]
    public void Purchase_ActiveSession_IsExtended()
    {
        var aggregate = Aggregate(40, YouTube());
        PointsLedgerService.PurchaseUnlock(aggregate, "t1", 5, Now);
        var id = aggregate.UnlockSessions[0].Id;

        PointsLedgerService.PurchaseUnlock(aggregate, "t1", 5, Now.AddMinutes(1));

        var session = Assert.Single(aggregate.UnlockSessions);
        Assert.Equal(id, session.Id);
        Assert.Equal(Now.AddMinutes(10), session.ExpiresAtUtc);
        Assert.Equal(10, session.MinutesPurchased);
        Assert.Equal(20, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void Purchase_ExpiredSession_StartsNewFromNow()
    {
        var aggregate = Aggregate(40, YouTube());
        PointsLedgerService.PurchaseUnlock(aggregate, "t1", 5, Now);

        var later = Now.AddHours(1);
        PointsLedgerService.PurchaseUnlock(aggregate, "t1", 5, later);

        Assert.Equal(2, aggregate.UnlockSessions.Count);
        Assert.Equal(later.AddMinutes(5), aggregate.UnlockSessions[1].ExpiresAtUtc);
    }

    [Fact]
    public void Purchase_Global_NeedsNoTarget()
    {
        var aggregate = Aggregate(10);
        PointsLedgerService.PurchaseUnlock(aggregate, FocusConstants.GlobalTargetId, 5, Now);
        Assert.Equal(0, aggregate.Profile.CurrentPoints);
    }

    [Fact]
    public void Purchase_Errors()
    {
        AssertError(ErrorCodes.ValidationFailed, () => PointsLedgerService.PurchaseUnlock(Aggregate(40, YouTube()), "t1", 0, Now));
        AssertError(ErrorCodes.ValidationFailed, () => PointsLedgerService.PurchaseUnlock(Aggregate(400, YouTube()), "t1", 121, Now));
        AssertError(ErrorCodes.TargetNotFound, () => PointsLedgerService.PurchaseUnlock(Aggregate(40), "x", 5, Now));
        AssertError(ErrorCodes.TargetDisabled, () => PointsLedgerService.PurchaseUnlock(Aggregate(40, YouTube(enabled: false)), "t1", 5, Now));
        AssertError(ErrorCodes.PointDebtActive, () => PointsLedgerService.PurchaseUnlock(Aggregate(-10, YouTube()), "t1", 5, Now));
        AssertError(ErrorCodes.InsufficientPoints, () => PointsLedgerService.PurchaseUnlock(Aggregate(9, YouTube()), "t1", 5, Now));
    }

    [Fact]
    public void Purchase_Failure_ChangesNothing()
    {
        var aggregate = Aggregate(9, YouTube());
        Assert.Throws<FocusDomainException>(() => PointsLedgerService.PurchaseUnlock(aggregate, "t1", 5, Now));
        Assert.Equal(9, aggregate.Profile.CurrentPoints);
        Assert.Empty(aggregate.UnlockSessions);
    }

    [Theory]
    [InlineData("https://www.YouTube.com/watch?v=1", "youtube.com")]
    [InlineData("HTTP://m.youtube.com:8080/x", "m.youtube.com")]
    [InlineData(" x.com ", "x.com")]
    [InlineData("example.com.", "example.com")]
    [InlineData("blocked.localtest.me", "blocked.localtest.me")]
    public void NormalizeDomain_ReturnsBareHost(string input, string expected) =>
        Assert.Equal(expected, TargetValidator.NormalizeDomain(input));

    [Theory]
    [InlineData("")]
    [InlineData("localhost")]
    [InlineData("nie domena.com")]
    [InlineData("-zla.com")]
    [InlineData("a@b.com")]
    [InlineData(null)]
    public void NormalizeDomain_Invalid_ReturnsNull(string? input) =>
        Assert.Null(TargetValidator.NormalizeDomain(input));

    [Fact]
    public void Create_NormalizesAndDeduplicatesDomains()
    {
        var target = TargetValidator.Create(new CreateBlockedTargetRequest(" YT ", null, ["youtube.com", "https://www.youtube.com/"]), "u1", Now);
        Assert.Equal("YT", target.Name);
        Assert.Equal(["youtube.com"], target.Domains);
        Assert.StartsWith("target_", target.Id, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_ValidationErrors()
    {
        AssertError(ErrorCodes.ValidationFailed, () => TargetValidator.Create(new("", "a.b", null), "u", Now));
        AssertError(ErrorCodes.ValidationFailed, () => TargetValidator.Create(new(new string('x', 61), "a.b", null), "u", Now));
        AssertError(ErrorCodes.ValidationFailed, () => TargetValidator.Create(new("N", null, null), "u", Now));
        AssertError(ErrorCodes.ValidationFailed, () => TargetValidator.Create(new("N", "bez_kropki", null), "u", Now));
        AssertError(ErrorCodes.ValidationFailed, () => TargetValidator.Create(new("N", null, ["zla domena"]), "u", Now));
        var tooMany = Enumerable.Range(0, 21).Select(i => $"d{i}.com").ToList();
        AssertError(ErrorCodes.LimitExceeded, () => TargetValidator.Create(new("N", null, tooMany), "u", Now));
    }

    [Fact]
    public void ApplyUpdate_ChangesOnlyGivenFields_AndKeepsDestination()
    {
        var target = YouTube();

        TargetValidator.ApplyUpdate(target, new UpdateBlockedTargetRequest(null, null, null, false));
        Assert.False(target.IsEnabled);
        Assert.Equal("YouTube", target.Name);

        TargetValidator.ApplyUpdate(target, new UpdateBlockedTargetRequest("YT", "", ["x.com"], null));
        Assert.Equal("YT", target.Name);
        Assert.Null(target.AndroidPackageName);
        Assert.Equal(["x.com"], target.Domains);

        AssertError(ErrorCodes.ValidationFailed, () => TargetValidator.ApplyUpdate(target, new UpdateBlockedTargetRequest(null, null, [], null)));
    }

    [Fact]
    public void BlockEvaluator_TargetSession_Unlocks_OnlyThatTarget()
    {
        var other = new BlockedTarget { Id = "t2", Name = "X", AndroidPackageName = "com.twitter.android" };
        var state = State([YouTube(), other], [new UnlockSession { TargetId = "t1", ExpiresAtUtc = Now.AddMinutes(1) }]);

        Assert.Equal(["t2"], BlockEvaluator.GetBlockedTargets(state, Now).Select(t => t.Id));
        Assert.False(BlockEvaluator.IsPackageBlocked("com.google.android.youtube", state, Now));
        Assert.True(BlockEvaluator.IsPackageBlocked("com.twitter.android", state, Now));
    }

    [Fact]
    public void BlockEvaluator_GlobalSession_UnlocksEverything()
    {
        var state = State([YouTube()], [new UnlockSession { TargetId = FocusConstants.GlobalTargetId, ExpiresAtUtc = Now.AddMinutes(1) }]);
        Assert.Empty(BlockEvaluator.GetBlockedTargets(state, Now));
    }

    [Fact]
    public void BlockEvaluator_ExpiredSession_Blocks_AndDisabledTargetDoesNot()
    {
        var expired = State([YouTube()], [new UnlockSession { TargetId = "t1", ExpiresAtUtc = Now }]);
        Assert.True(BlockEvaluator.IsPackageBlocked("com.google.android.youtube", expired, Now));

        var disabled = State([YouTube(enabled: false)], []);
        Assert.False(BlockEvaluator.IsPackageBlocked("com.google.android.youtube", disabled, Now));
        Assert.Empty(BlockEvaluator.GetBlockedTargets(disabled, Now));
    }

    [Fact]
    public void BlockEvaluator_FindsTarget_ForPackage()
    {
        var state = State([YouTube()], []);
        Assert.True(BlockEvaluator.TryFindBlockedPackage("com.google.android.youtube", state, Now, out var target));
        Assert.Equal("t1", target!.Id);
        Assert.False(BlockEvaluator.TryFindBlockedPackage("com.inna", state, Now, out _));
    }

    [Fact]
    public void BlockEvaluator_NextExpiry_IsEarliestFutureSession()
    {
        var state = State([], [
            new UnlockSession { ExpiresAtUtc = Now.AddMinutes(-1) },
            new UnlockSession { ExpiresAtUtc = Now.AddMinutes(9) },
            new UnlockSession { ExpiresAtUtc = Now.AddMinutes(3) },
        ]);
        Assert.Equal(Now.AddMinutes(3), BlockEvaluator.GetNextExpiryUtc(state, Now));
        Assert.Null(BlockEvaluator.GetNextExpiryUtc(State([], []), Now));
    }
}
