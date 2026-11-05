using FocusPoints.Shared;

namespace FocusPoints.Tests;

public class FocusConstantsTests
{
    [Fact]
    public void BusinessRules_HaveExpectedValues()
    {
        Assert.Equal(2, FocusConstants.PointsPerMinute);
        Assert.Equal(0.66, FocusConstants.WorkToRewardRatio);
        Assert.Equal(-100, FocusConstants.MinPointsBalance);
        Assert.Equal(182, FocusConstants.SubtaskMinutesMax);
        Assert.Equal(60, FocusConstants.MaxActiveTasks);
        Assert.Equal([5, 15, 30], FocusConstants.ShopPackagesMinutes);
    }
}
