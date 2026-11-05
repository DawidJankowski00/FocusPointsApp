using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Services;

namespace FocusPoints.Tests;

public class PointsCalculatorTests
{
    [Theory]
    [InlineData(5, 3)]
    [InlineData(25, 17)]
    [InlineData(30, 20)]
    [InlineData(125, 83)]
    [InlineData(480, 317)]
    public void TimeBased_RoundsAwayFromZero(int minutes, int expected) =>
        Assert.Equal(expected, PointsCalculator.CalculateTimeBasedPoints(minutes));

    [Theory]
    [InlineData(4)]
    [InlineData(481)]
    public void TimeBased_OutOfRange_Throws(int minutes)
    {
        var ex = Assert.Throws<FocusDomainException>(() => PointsCalculator.CalculateTimeBasedPoints(minutes));
        Assert.Equal(ErrorCodes.ValidationFailed, ex.ErrorCode);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(7, 8)]
    [InlineData(120, 120)]
    [InlineData(121, 120)]
    [InlineData(0, 2)]
    [InlineData(119, 120)]
    public void NormalizeAiPoints_ClampsAndRoundsUpToEven(int raw, int expected) =>
        Assert.Equal(expected, PointsCalculator.NormalizeAiPoints(raw));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(10, 4)]
    [InlineData(30, 8)]
    [InlineData(40, 10)]
    public void CompletionBonus_IsQuarterRoundedUpToEven(int sum, int expected) =>
        Assert.Equal(expected, PointsCalculator.CalculateCompletionBonus(sum));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(7, 4)]
    [InlineData(30, 15)]
    [InlineData(500, 200)]
    public void DefaultPenalty_IsHalfRoundedUpAndCapped(int reward, int expected) =>
        Assert.Equal(expected, PointsCalculator.CalculateDefaultPenalty(reward));

    [Theory]
    [InlineData(1, 2)]
    [InlineData(15, 30)]
    [InlineData(120, 240)]
    public void UnlockCost_IsTwoPointsPerMinute(int minutes, int expected) =>
        Assert.Equal(expected, PointsCalculator.CalculateUnlockCost(minutes));

    [Theory]
    [InlineData(0)]
    [InlineData(121)]
    public void UnlockCost_OutOfRange_Throws(int minutes) =>
        Assert.Throws<FocusDomainException>(() => PointsCalculator.CalculateUnlockCost(minutes));
}
