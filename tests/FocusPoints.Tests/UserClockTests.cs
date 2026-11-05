using FocusPoints.Shared.Time;

namespace FocusPoints.Tests;

public class UserClockTests
{
    private static DateTime Utc(int year, int month, int day, int hour, int minute = 0) =>
        new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

    [Fact]
    public void Warsaw_LateUtcEvening_IsNextLocalDay() =>
        Assert.Equal(new DateOnly(2026, 11, 5), UserClock.GetLocalDate(Utc(2026, 11, 4, 23, 30), "Europe/Warsaw"));

    [Fact]
    public void Warsaw_SpringForward_UsesSummerOffset()
    {
        // 2026-03-29: CET -> CEST. 22:30 UTC to już 00:30 CEST następnego dnia.
        Assert.Equal(new DateOnly(2026, 3, 30), UserClock.GetLocalDate(Utc(2026, 3, 29, 22, 30), "Europe/Warsaw"));
        Assert.Equal(new DateOnly(2026, 3, 29), UserClock.GetLocalDate(Utc(2026, 3, 29, 21, 30), "Europe/Warsaw"));
    }

    [Fact]
    public void Warsaw_FallBack_UsesWinterOffset()
    {
        // 2026-10-25: CEST -> CET. 22:30 UTC to 23:30 CET tego samego dnia.
        Assert.Equal(new DateOnly(2026, 10, 25), UserClock.GetLocalDate(Utc(2026, 10, 25, 22, 30), "Europe/Warsaw"));
    }

    [Fact]
    public void WindowsIdentifier_IsAccepted()
    {
        Assert.True(TimeZoneResolver.TryResolve("Central European Standard Time", out _));
        Assert.Equal(new DateOnly(2026, 11, 5), UserClock.GetLocalDate(Utc(2026, 11, 4, 23, 30), "Central European Standard Time"));
    }

    [Fact]
    public void IanaIdentifier_IsAccepted() =>
        Assert.True(TimeZoneResolver.TryResolve("America/New_York", out _));

    [Theory]
    [InlineData("Nie/Istnieje")]
    [InlineData("")]
    [InlineData(null)]
    public void GarbageIdentifier_FallsBackToUtc(string? id)
    {
        Assert.False(TimeZoneResolver.TryResolve(id, out _));
        Assert.Equal(new DateOnly(2026, 11, 4), UserClock.GetLocalDate(Utc(2026, 11, 4, 23, 30), id));
    }
}
