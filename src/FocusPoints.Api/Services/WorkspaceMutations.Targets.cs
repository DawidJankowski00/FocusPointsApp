using FocusPoints.Shared;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Validation;

namespace FocusPoints.Api.Services;

public static partial class WorkspaceMutations
{
    public static FocusWorkspaceService.Mutation CreateTarget(CreateBlockedTargetRequest request) =>
        (aggregate, utcNow) =>
        {
            if (aggregate.BlockedTargets.Count >= FocusConstants.MaxBlockedTargets)
            {
                throw new FocusDomainException(ErrorCodes.LimitExceeded, $"Możesz mieć najwyżej {FocusConstants.MaxBlockedTargets} blokad.");
            }

            var target = TargetValidator.Create(request, aggregate.Profile.UserId, utcNow);
            aggregate.BlockedTargets.Add(target);

            var result = new DomainResult { Message = $"Dodano blokadę: {target.Name}" };
            result.ChangedTargets.Add(target);
            return result;
        };

    public static FocusWorkspaceService.Mutation UpdateTarget(string targetId, UpdateBlockedTargetRequest request) =>
        (aggregate, _) =>
        {
            var target = FindTarget(aggregate, targetId);
            TargetValidator.ApplyUpdate(target, request);

            var result = new DomainResult { Message = $"Zapisano blokadę: {target.Name}" };
            result.ChangedTargets.Add(target);
            return result;
        };

    /// <summary>Usuwa też sesje odblokowania tego celu.</summary>
    public static FocusWorkspaceService.Mutation DeleteTarget(string targetId) =>
        (aggregate, _) =>
        {
            var target = FindTarget(aggregate, targetId);
            aggregate.BlockedTargets.Remove(target);

            var result = new DomainResult { Message = $"Usunięto blokadę: {target.Name}" };
            result.DeletedTargetIds.Add(target.Id);
            foreach (var session in aggregate.UnlockSessions.Where(s => s.TargetId == target.Id).ToList())
            {
                aggregate.UnlockSessions.Remove(session);
                result.DeletedUnlockIds.Add(session.Id);
            }

            return result;
        };

    private static BlockedTarget FindTarget(UserAggregate aggregate, string targetId) =>
        aggregate.BlockedTargets.Find(t => t.Id == targetId)
        ?? throw new FocusDomainException(ErrorCodes.TargetNotFound, "Nie znaleziono blokady.");
}
