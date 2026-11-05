namespace FocusPoints.Shared.Time;

public static class UserClock
{
    /// <summary>Data lokalna użytkownika. Zapisany niepoprawny identyfikator strefy oznacza UTC (bez wyjątku).</summary>
    public static DateOnly GetLocalDate(DateTime utcNow, string? timeZoneId)
    {
        var utc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        var local = TimeZoneResolver.TryResolve(timeZoneId, out var timeZone)
            ? TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone)
            : utc;
        return DateOnly.FromDateTime(local);
    }
}
