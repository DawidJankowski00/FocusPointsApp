using System.Text.Json;
using System.Text.Json.Serialization;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Serialization;
using SQLite;

namespace FocusPoints.Mobile.Core.Services;

public sealed record MobileAuthSession(string Token, string UserId, string Email, DateTime ExpiresAtUtc, string AuthMode);

public sealed record MobileApiSettings(string ApiBaseUrl);

public sealed record CachedUserState(UserStateResponse State, TimeSpan ServerClockOffset);

/// <summary>Source generator: aplikacja Android w trybie Release jest przycinana.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    UseStringEnumConverter = true,
    Converters = [typeof(UtcDateTimeConverter)])]
[JsonSerializable(typeof(MobileAuthSession))]
[JsonSerializable(typeof(MobileApiSettings))]
[JsonSerializable(typeof(CachedUserState))]
internal sealed partial class MobileJsonContext : JsonSerializerContext;

/// <summary>Trwały cache: sesja, ostatni stan i adres API. Ścieżkę pliku podaje aplikacja.</summary>
public sealed class LocalCacheDatabase(string databasePath, InMemoryBlockState blockState) : IDisposable
{
    private const string SessionKey = "auth_session";
    private const string StateKey = "user_state";
    private const string SettingsKey = "api_settings";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private SQLiteAsyncConnection? _connection;

    [Table("CacheEntry")]
    public sealed class CacheEntryEntity
    {
        [PrimaryKey]
        public string Key { get; set; } = string.Empty;

        public string JsonValue { get; set; } = string.Empty;

        public DateTime UpdatedAtUtc { get; set; }
    }

    public void Dispose()
    {
        _connection?.CloseAsync().GetAwaiter().GetResult();
        _gate.Dispose();
    }

    public Task<MobileAuthSession?> GetSessionAsync() => ReadAsync(SessionKey, MobileJsonContext.Default.MobileAuthSession);

    public Task SaveSessionAsync(MobileAuthSession session) => WriteAsync(SessionKey, session, MobileJsonContext.Default.MobileAuthSession);

    public Task<MobileApiSettings?> GetSettingsAsync() => ReadAsync(SettingsKey, MobileJsonContext.Default.MobileApiSettings);

    public Task SaveSettingsAsync(MobileApiSettings settings) => WriteAsync(SettingsKey, settings, MobileJsonContext.Default.MobileApiSettings);

    public Task<CachedUserState?> GetStateAsync() => ReadAsync(StateKey, MobileJsonContext.Default.CachedUserState);

    public Task SaveStateAsync(UserStateResponse state, TimeSpan serverClockOffset) =>
        WriteAsync(StateKey, new CachedUserState(state, serverClockOffset), MobileJsonContext.Default.CachedUserState);

    /// <summary>Wylogowanie lub odrzucony token: brak sesji oznacza brak blokowania.</summary>
    public async Task ClearAccountAsync()
    {
        var connection = await GetConnectionAsync().ConfigureAwait(false);
        await connection.DeleteAsync<CacheEntryEntity>(SessionKey).ConfigureAwait(false);
        await connection.DeleteAsync<CacheEntryEntity>(StateKey).ConfigureAwait(false);
        blockState.UpdateFromState(null);
    }

    /// <summary>Ładuje ostatni stan do RAM przy starcie aplikacji lub samej usługi po restarcie telefonu.</summary>
    public async Task EnsureHydratedAsync()
    {
        if (blockState.LatestState is not null)
        {
            return;
        }

        var cached = await GetStateAsync().ConfigureAwait(false);
        if (cached is not null)
        {
            blockState.RestoreFromCache(cached.State, cached.ServerClockOffset);
        }
    }

    private async Task<T?> ReadAsync<T>(string key, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo)
        where T : class
    {
        var connection = await GetConnectionAsync().ConfigureAwait(false);
        var entry = await connection.FindAsync<CacheEntryEntity>(key).ConfigureAwait(false);
        if (entry is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(entry.JsonValue, typeInfo);
        }
        catch (JsonException)
        {
            // Uszkodzony wpis nie może zablokować startu aplikacji.
            await connection.DeleteAsync<CacheEntryEntity>(key).ConfigureAwait(false);
            return null;
        }
    }

    private async Task WriteAsync<T>(string key, T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo)
    {
        var connection = await GetConnectionAsync().ConfigureAwait(false);
        await connection.InsertOrReplaceAsync(new CacheEntryEntity
        {
            Key = key,
            JsonValue = JsonSerializer.Serialize(value, typeInfo),
            UpdatedAtUtc = DateTime.UtcNow,
        }).ConfigureAwait(false);
    }

    private async Task<SQLiteAsyncConnection> GetConnectionAsync()
    {
        if (_connection is not null)
        {
            return _connection;
        }

        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_connection is null)
            {
                var connection = new SQLiteAsyncConnection(databasePath, SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.SharedCache);
                await connection.CreateTableAsync<CacheEntryEntity>().ConfigureAwait(false);
                _connection = connection;
            }

            return _connection;
        }
        finally
        {
            _gate.Release();
        }
    }
}
