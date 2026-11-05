using System.Diagnostics.CodeAnalysis;

namespace FocusPoints.Shared.Time;

public static class TimeZoneResolver
{
    /// <summary>Akceptuje identyfikatory IANA (Chrome, Android) oraz Windows.</summary>
    public static bool TryResolve(string? id, [NotNullWhen(true)] out TimeZoneInfo? timeZone)
    {
        timeZone = null;
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out timeZone))
        {
            return true;
        }

        return TimeZoneInfo.TryConvertIanaIdToWindowsId(id, out var windowsId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(windowsId, out timeZone);
    }
}
