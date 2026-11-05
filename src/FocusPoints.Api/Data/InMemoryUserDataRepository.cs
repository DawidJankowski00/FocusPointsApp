using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using FocusPoints.Api.Configuration;
using FocusPoints.Shared;
using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FocusPoints.Api.Data;

/// <summary>Magazyn deweloperski: głębokie kopie przez JSON, licznikowy ETag i opcjonalny atomowy zapis do pliku.</summary>
public sealed partial class InMemoryUserDataRepository : IUserDataRepository, IDisposable
{
    public const string StorageName = StorageOptions.InMemory;

    private static readonly JsonSerializerOptions SnapshotOptions = new(FocusJson.Options)
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(FocusJsonContext.Default, new DefaultJsonTypeInfoResolver()),
    };

    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<InMemoryUserDataRepository> _logger;
    private readonly string? _filePath;
    private Dictionary<string, UserDocuments> _users = [];

    public InMemoryUserDataRepository(
        IOptions<StorageOptions> options,
        TimeProvider timeProvider,
        ILogger<InMemoryUserDataRepository> logger)
    {
        ArgumentNullException.ThrowIfNull(options);

        _timeProvider = timeProvider;
        _logger = logger;
        _filePath = options.Value.ResolvedInMemoryFilePath;
        LoadFile();
    }

    public async Task<UserAggregate?> LoadAggregateAsync(string userId, CancellationToken ct)
    {
        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!_users.TryGetValue(userId, out var docs) || docs.Profile is null)
            {
                return null;
            }

            return new UserAggregate
            {
                Profile = Copy(docs.Profile),
                Tasks = docs.Tasks.ConvertAll(Copy),
                BlockedTargets = docs.Targets.ConvertAll(Copy),
                UnlockSessions = docs.Unlocks.ConvertAll(Copy),
            };
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task SaveChangesAsync(string userId, ChangeSet changes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(changes);

        changes.EnsureWithinBatchLimit();

        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!_users.TryGetValue(userId, out var docs))
            {
                docs = new UserDocuments();
                _users[userId] = docs;
            }

            // Sprawdzenie konfliktu przed pierwszą zmianą: wszystko albo nic.
            if (changes.Profile is { } profile)
            {
                var currentEtag = docs.Profile?.ETag;
                if (!string.Equals(profile.ETag, currentEtag, StringComparison.Ordinal))
                {
                    throw new ConcurrencyConflictException();
                }

                var saved = Copy(profile);
                saved.ETag = (docs.NextEtag++).ToString(System.Globalization.CultureInfo.InvariantCulture);
                docs.Profile = saved;
                profile.ETag = saved.ETag;
            }

            Upsert(docs.Tasks, changes.UpsertTasks, t => t.Id);
            docs.Tasks.RemoveAll(t => changes.DeleteTaskIds.Contains(t.Id));
            Upsert(docs.Targets, changes.UpsertTargets, t => t.Id);
            docs.Targets.RemoveAll(t => changes.DeleteTargetIds.Contains(t.Id));
            Upsert(docs.Unlocks, changes.UpsertUnlocks, u => u.Id);
            docs.Unlocks.RemoveAll(u => changes.DeleteUnlockIds.Contains(u.Id));
            docs.Ledger.AddRange(changes.NewLedgerEntries.Select(Copy));

            PurgeExpired(docs);
            await SaveFileAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<IReadOnlyList<LedgerEntry>> GetHistoryAsync(string userId, DateTime sinceUtc, CancellationToken ct)
    {
        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!_users.TryGetValue(userId, out var docs))
            {
                return [];
            }

            return docs.Ledger
                .Where(e => e.CreatedAtUtc >= sinceUtc)
                .OrderByDescending(e => e.CreatedAtUtc)
                .Select(Copy)
                .ToList();
        }
        finally
        {
            _lock.Release();
        }
    }

    public Task<StorageHealth> CheckHealthAsync(CancellationToken ct) =>
        Task.FromResult(new StorageHealth(StorageName, StorageHealth.Ok));

    public void Dispose() => _lock.Dispose();

    private static T Copy<T>(T value) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, FocusJson.Options), FocusJson.Options)!;

    private static void Upsert<T>(List<T> documents, List<T> changed, Func<T, string> id)
    {
        foreach (var document in changed)
        {
            documents.RemoveAll(d => id(d) == id(document));
            documents.Add(Copy(document));
        }
    }

    /// <summary>Odpowiednik TTL dokumentów w Cosmos DB, żeby plik deweloperski nie rósł bez końca.</summary>
    private void PurgeExpired(UserDocuments docs)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        docs.Ledger.RemoveAll(e => e.CreatedAtUtc + FocusConstants.LedgerEntryTtl < now);
        docs.Unlocks.RemoveAll(u => u.ExpiresAtUtc + FocusConstants.UnlockSessionTtlAfterExpiry < now);
    }

    private void LoadFile()
    {
        if (_filePath is null || !File.Exists(_filePath))
        {
            return;
        }

        try
        {
            _users = JsonSerializer.Deserialize<Dictionary<string, UserDocuments>>(File.ReadAllText(_filePath), SnapshotOptions) ?? [];
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            LogCorruptFile(_logger, exception, _filePath);
            _users = [];
        }
    }

    private async Task SaveFileAsync(CancellationToken ct)
    {
        if (_filePath is null)
        {
            return;
        }

        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = _filePath + ".tmp";
        await File.WriteAllTextAsync(temporaryPath, JsonSerializer.Serialize(_users, SnapshotOptions), ct).ConfigureAwait(false);
        File.Move(temporaryPath, _filePath, overwrite: true);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Plik danych {FilePath} jest uszkodzony lub nieczytelny; start z czystym stanem.")]
    private static partial void LogCorruptFile(ILogger logger, Exception exception, string filePath);

    private sealed class UserDocuments
    {
        public UserProfile? Profile { get; set; }
        public long NextEtag { get; set; } = 1;
        public List<TaskItem> Tasks { get; set; } = [];
        public List<BlockedTarget> Targets { get; set; } = [];
        public List<UnlockSession> Unlocks { get; set; } = [];
        public List<LedgerEntry> Ledger { get; set; } = [];
    }
}
