using System.Net;
using System.Net.Security;
using Azure.Identity;
using FocusPoints.Api.Configuration;
using FocusPoints.Shared;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FocusPoints.Api.Data;

/// <summary>
/// Inicjalizacja bazy. Błąd nigdy nie zabija procesu: stan przechodzi na "unavailable",
/// żądania dostają 503, a kolejna próba następuje najwcześniej po 30 s.
/// </summary>
public sealed partial class CosmosInitializer(
    IOptions<CosmosOptions> options,
    TimeProvider timeProvider,
    ILogger<CosmosInitializer> logger) : IHostedService, IDisposable
{
    private static readonly TimeSpan InitTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private CosmosClient? _client;
    private volatile Container? _container;
    private DateTimeOffset? _lastAttempt;

    public string Status => _container is null ? StorageHealth.Unavailable : StorageHealth.Ok;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        // Host startuje od razu, nawet gdy baza jest nieosiągalna.
        _ = Task.Run(() => TryInitializeAsync(CancellationToken.None), CancellationToken.None);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task<Container> GetContainerAsync(CancellationToken ct)
    {
        var container = _container;
        if (container is not null)
        {
            return container;
        }

        await TryInitializeAsync(ct).ConfigureAwait(false);
        return _container ?? throw new StorageUnavailableException();
    }

    public void Dispose()
    {
        _client?.Dispose();
        _gate.Dispose();
    }

    private async Task TryInitializeAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var now = timeProvider.GetUtcNow();
            if (_container is not null || (_lastAttempt is { } last && now - last < RetryInterval))
            {
                return;
            }

            _lastAttempt = now;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(InitTimeout);
            _container = await InitializeAsync(timeout.Token).ConfigureAwait(false);
            LogReady(logger, FocusConstants.CosmosDatabaseName, FocusConstants.CosmosContainerName);
        }
        catch (Exception exception) when (IsStorageFailure(exception) || exception is ArgumentException or FormatException)
        {
            LogUnavailable(logger, exception);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Container> InitializeAsync(CancellationToken ct)
    {
        _client ??= CreateClient();

        if (!options.Value.AutoCreateDatabase)
        {
            var existing = _client.GetContainer(FocusConstants.CosmosDatabaseName, FocusConstants.CosmosContainerName);
            await existing.ReadContainerAsync(cancellationToken: ct).ConfigureAwait(false);
            return existing;
        }

        Database database = await _client.CreateDatabaseIfNotExistsAsync(FocusConstants.CosmosDatabaseName, cancellationToken: ct).ConfigureAwait(false);
        var properties = new ContainerProperties(FocusConstants.CosmosContainerName, FocusConstants.CosmosPartitionKeyPath)
        {
            DefaultTimeToLive = -1,
        };
        return await database.CreateContainerIfNotExistsAsync(properties, cancellationToken: ct).ConfigureAwait(false);
    }

    private CosmosClient CreateClient()
    {
        var clientOptions = new CosmosClientOptions
        {
            Serializer = new CosmosSystemTextJsonSerializer(),
            RequestTimeout = TimeSpan.FromSeconds(10),
        };

        if (IsDevelopment)
        {
            clientOptions.ConnectionMode = ConnectionMode.Gateway;
            clientOptions.LimitToEndpoint = true;
            clientOptions.HttpClientFactory = () => new HttpClient(new HttpClientHandler
            {
                // Samopodpisany certyfikat emulatora akceptujemy wyłącznie dla adresów lokalnych.
                ServerCertificateCustomValidationCallback = (request, _, _, errors) =>
                    errors == SslPolicyErrors.None || request.RequestUri is { Host: "localhost" or "127.0.0.1" },
            });
        }

        // W chmurze bez klucza: Managed Identity + Cosmos:AccountEndpoint.
        if (options.Value.AccountEndpoint is { } endpoint)
        {
            return new CosmosClient(endpoint.ToString(), new DefaultAzureCredential(), clientOptions);
        }

        var connectionString = options.Value.ConnectionString;
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Brak Cosmos:ConnectionString lub Cosmos:AccountEndpoint.");
        }

        return new CosmosClient(connectionString, clientOptions);
    }

    private static bool IsDevelopment =>
        string.Equals(Environment.GetEnvironmentVariable("AZURE_FUNCTIONS_ENVIRONMENT"), "Development", StringComparison.OrdinalIgnoreCase);

    internal static bool IsStorageFailure(Exception exception) =>
        exception is HttpRequestException or OperationCanceledException or TimeoutException
        || exception is CosmosException { StatusCode: not (HttpStatusCode.Conflict or HttpStatusCode.PreconditionFailed) };

    [LoggerMessage(Level = LogLevel.Information, Message = "Cosmos DB gotowy: {Database}/{Container}.")]
    private static partial void LogReady(ILogger logger, string database, string container);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cosmos DB jest niedostępny. Uruchom emulator lub ustaw Storage:Provider=InMemory.")]
    private static partial void LogUnavailable(ILogger logger, Exception exception);
}
