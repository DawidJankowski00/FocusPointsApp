using FocusPoints.Api.Configuration;
using FocusPoints.Api.Data;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FocusPoints.Tests.Data;

/// <summary>Kontrakt repozytorium na żywym emulatorze. Connection string podaje zmienna FOCUSPOINTS_COSMOS_CONNECTION.</summary>
public sealed class CosmosUserDataRepositoryTests : UserDataRepositoryContractTests, IDisposable
{
    private readonly CosmosInitializer _initializer;

    public CosmosUserDataRepositoryTests()
    {
        Environment.SetEnvironmentVariable("AZURE_FUNCTIONS_ENVIRONMENT", "Development");
        var options = new CosmosOptions
        {
            ConnectionString = Environment.GetEnvironmentVariable("FOCUSPOINTS_COSMOS_CONNECTION"),
            AutoCreateDatabase = true,
        };
        _initializer = new CosmosInitializer(Options.Create(options), TimeProvider.System, NullLogger<CosmosInitializer>.Instance);
        Repository = new CosmosUserDataRepository(_initializer);
        Repository.LoadAggregateAsync("init", CancellationToken.None).GetAwaiter().GetResult();
    }

    protected override IUserDataRepository Repository { get; }

    public void Dispose() => _initializer.Dispose();
}
