using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Models;

namespace FocusPoints.Api.Data;

public sealed record StorageHealth(string Storage, string Status)
{
    public const string Ok = "ok";
    public const string Unavailable = "unavailable";
}

/// <summary>Celowo mały interfejs: jeden odczyt agregatu i jeden atomowy zapis.</summary>
public interface IUserDataRepository
{
    /// <summary>Agregat użytkownika albo null, gdy użytkownik nie ma jeszcze profilu.</summary>
    Task<UserAggregate?> LoadAggregateAsync(string userId, CancellationToken ct);

    /// <summary>Zapisuje wszystko albo nic. Konflikt ETag profilu kończy się ConcurrencyConflictException.</summary>
    Task SaveChangesAsync(string userId, ChangeSet changes, CancellationToken ct);

    Task<IReadOnlyList<LedgerEntry>> GetHistoryAsync(string userId, DateTime sinceUtc, CancellationToken ct);

    Task<StorageHealth> CheckHealthAsync(CancellationToken ct);
}
