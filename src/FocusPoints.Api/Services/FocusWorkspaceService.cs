using FocusPoints.Api.Auth;
using FocusPoints.Api.Data;
using FocusPoints.Api.Realtime;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Services;
using FocusPoints.Shared.Time;
using Microsoft.Extensions.Logging;

namespace FocusPoints.Api.Services;

/// <summary>
/// Orkiestracja każdej operacji: odczyt → leniwe rozliczenie dnia → mutacja → atomowy zapis →
/// powiadomienie. Konflikt ETag ponawia całość od odczytu (maks. 3 próby).
/// </summary>
public sealed partial class FocusWorkspaceService(
    IUserDataRepository repository,
    IRealtimeNotifier realtime,
    TimeProvider timeProvider,
    ILogger<FocusWorkspaceService> logger)
{
    private const int MaxAttempts = 3;

    public delegate DomainResult Mutation(UserAggregate aggregate, DateTime utcNow);

    public async Task<ActionResponse> ExecuteAsync(UserContext user, Mutation mutation, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(mutation);

        for (var attempt = 1; ; attempt++)
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            var (aggregate, created) = await LoadOrCreateAsync(user, utcNow, ct).ConfigureAwait(false);
            var rollover = PointsLedgerService.EvaluateDailyRollover(aggregate, utcNow);
            var result = mutation(aggregate, utcNow);
            var changes = ChangeSet.From(aggregate, created, rollover.Result, result);

            try
            {
                if (!changes.IsEmpty)
                {
                    await repository.SaveChangesAsync(user.UserId, changes, ct).ConfigureAwait(false);
                    await NotifyAsync(user.UserId, ct).ConfigureAwait(false);
                }
            }
            catch (ConcurrencyConflictException) when (attempt < MaxAttempts)
            {
                LogRetry(logger, user.UserId, attempt);
                continue;
            }

            return new ActionResponse(BuildState(aggregate, utcNow), result.PointsDelta, result.Message);
        }
    }

    public async Task<UserStateResponse> GetStateAsync(UserContext user, CancellationToken ct)
    {
        var response = await ExecuteAsync(user, static (_, _) => new DomainResult(), ct).ConfigureAwait(false);
        return response.State;
    }

    public static UserStateResponse BuildState(UserAggregate aggregate, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        var profile = aggregate.Profile;
        // ETag jest wewnętrznym szczegółem zapisu i nie trafia do klientów.
        profile.ETag = null;

        return new UserStateResponse(
            profile,
            aggregate.Tasks.OrderBy(t => t.IsDone).ThenBy(t => t.CreatedAtUtc).ToList(),
            aggregate.BlockedTargets.OrderBy(t => t.CreatedAtUtc).ToList(),
            aggregate.UnlockSessions.Where(u => u.ExpiresAtUtc > utcNow).ToList(),
            utcNow,
            UserClock.GetLocalDate(utcNow, profile.TimeZoneId),
            profile.CurrentPoints < 0);
    }

    private async Task<(UserAggregate Aggregate, DomainResult Created)> LoadOrCreateAsync(UserContext user, DateTime utcNow, CancellationToken ct)
    {
        var existing = await repository.LoadAggregateAsync(user.UserId, ct).ConfigureAwait(false);
        if (existing is not null)
        {
            return (existing, new DomainResult());
        }

        var profile = new UserProfile
        {
            Id = UserProfile.IdFor(user.UserId),
            UserId = user.UserId,
            Email = user.Email,
            DisplayName = user.DisplayName,
            CreatedAtUtc = utcNow,
            LastDailyResetDate = UserClock.GetLocalDate(utcNow, "UTC"),
        };

        return (new UserAggregate { Profile = profile }, new DomainResult { ProfileChanged = true });
    }

    private async Task NotifyAsync(string userId, CancellationToken ct)
    {
        try
        {
            await realtime.NotifyStateChangedAsync(userId, ct).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Błąd powiadomienia nigdy nie przerywa operacji biznesowej.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogNotifyFailed(logger, exception, userId);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Konflikt ETag użytkownika {UserId}, próba {Attempt}: ponawiam.")]
    private static partial void LogRetry(ILogger logger, string userId, int attempt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Nie udało się wysłać powiadomienia do użytkownika {UserId}.")]
    private static partial void LogNotifyFailed(ILogger logger, Exception exception, string userId);
}
