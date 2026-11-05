using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Models;

namespace FocusPoints.Shared.Services;

/// <summary>Ocena blokad używana przez API i aplikację Android.</summary>
public static class BlockEvaluator
{
    public static bool IsUnlocked(string targetId, IEnumerable<UnlockSession> sessions, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(sessions);

        foreach (var session in sessions)
        {
            if (session.ExpiresAtUtc > nowUtc
                && (session.TargetId == targetId || session.TargetId == FocusConstants.GlobalTargetId))
            {
                return true;
            }
        }

        return false;
    }

    public static IReadOnlyList<BlockedTarget> GetBlockedTargets(UserStateResponse state, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(state);

        return state.BlockedTargets
            .Where(t => t.IsEnabled && !IsUnlocked(t.Id, state.ActiveUnlocks, nowUtc))
            .ToList();
    }

    public static bool IsPackageBlocked(string packageName, UserStateResponse state, DateTime nowUtc) =>
        TryFindBlockedPackage(packageName, state, nowUtc, out _);

    public static bool TryFindBlockedPackage(string packageName, UserStateResponse state, DateTime nowUtc, out BlockedTarget? target)
    {
        ArgumentNullException.ThrowIfNull(state);

        foreach (var candidate in state.BlockedTargets)
        {
            if (candidate.IsEnabled && string.Equals(candidate.AndroidPackageName, packageName, StringComparison.OrdinalIgnoreCase))
            {
                // Własna blokada ma pierwszeństwo: jej odblokowanie działa też w trybie "blokuj wszystko".
                var unlocked = IsUnlocked(candidate.Id, state.ActiveUnlocks, nowUtc);
                target = unlocked ? null : candidate;
                return !unlocked;
            }
        }

        var profile = state.Profile;
        if (profile.BlockAllApps
            && !profile.AllowedAndroidPackages.Contains(packageName, StringComparer.OrdinalIgnoreCase)
            && !IsUnlocked(FocusConstants.GlobalTargetId, state.ActiveUnlocks, nowUtc))
        {
            target = new BlockedTarget { Id = FocusConstants.GlobalTargetId, Name = packageName, AndroidPackageName = packageName };
            return true;
        }

        target = null;
        return false;
    }

    public static DateTime? GetNextExpiryUtc(UserStateResponse state, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(state);

        DateTime? next = null;
        foreach (var session in state.ActiveUnlocks)
        {
            if (session.ExpiresAtUtc > nowUtc && (next is null || session.ExpiresAtUtc < next))
            {
                next = session.ExpiresAtUtc;
            }
        }

        return next;
    }
}
