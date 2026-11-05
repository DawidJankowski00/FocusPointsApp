using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Time;

namespace FocusPoints.Shared.Services;

public static partial class PointsLedgerService
{
    public static DomainResult PurchaseUnlock(UserAggregate aggregate, string targetId, int minutes, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        var cost = PointsCalculator.CalculateUnlockCost(minutes);
        var profile = aggregate.Profile;
        var targetName = ResolveTargetName(aggregate, targetId);

        if (profile.CurrentPoints < 0)
        {
            throw new FocusDomainException(ErrorCodes.PointDebtActive, "Masz dług punktowy – najpierw odpracuj go zadaniami.");
        }

        if (profile.CurrentPoints < cost)
        {
            throw new FocusDomainException(ErrorCodes.InsufficientPoints, $"Za mało punktów: potrzeba {cost}, masz {profile.CurrentPoints}.");
        }

        var session = aggregate.UnlockSessions.Find(s => s.TargetId == targetId && s.ExpiresAtUtc > utcNow);
        if (session is null)
        {
            session = new UnlockSession
            {
                Id = UnlockSession.NewId(),
                UserId = profile.UserId,
                TargetId = targetId,
                StartedAtUtc = utcNow,
                ExpiresAtUtc = utcNow,
            };
            aggregate.UnlockSessions.Add(session);
        }

        session.ExpiresAtUtc = session.ExpiresAtUtc.AddMinutes(minutes);
        session.MinutesPurchased += minutes;
        session.PointsSpent += cost;
        session.RefreshTtl(utcNow);
        profile.CurrentPoints -= cost;

        var description = $"Zakup odblokowania: {targetName} ({minutes} min)";
        var result = new DomainResult { ProfileChanged = true, PointsDelta = -cost, Message = description };
        result.ChangedUnlocks.Add(session);
        var localDate = UserClock.GetLocalDate(utcNow, profile.TimeZoneId);
        result.NewLedgerEntries.Add(NewEntry(profile, LedgerEntryType.UnlockPurchased, -cost, description, session.Id, utcNow, localDate));
        return result;
    }

    private static string ResolveTargetName(UserAggregate aggregate, string targetId)
    {
        if (targetId == FocusConstants.GlobalTargetId)
        {
            return "wszystkie blokady";
        }

        var target = aggregate.BlockedTargets.Find(t => t.Id == targetId)
            ?? throw new FocusDomainException(ErrorCodes.TargetNotFound, "Nie znaleziono blokady.");

        return target.IsEnabled
            ? target.Name
            : throw new FocusDomainException(ErrorCodes.TargetDisabled, "Ta blokada jest wyłączona.");
    }
}
