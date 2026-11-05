using FocusPoints.Api.Configuration;
using FocusPoints.Api.Data;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace FocusPoints.Tests.Data;

public class CosmosInitializerTests
{
    private static CosmosInitializer Create(string? connection, TimeProvider? clock = null) => new(
        Options.Create(new CosmosOptions { ConnectionString = connection, AutoCreateDatabase = true }),
        clock ?? TimeProvider.System,
        NullLogger<CosmosInitializer>.Instance);

    [Theory]
    [InlineData(null)]
    [InlineData("AccountEndpoint=https://localhost:8081/;AccountKey=<klucz-emulatora>")]
    public async Task BadConfiguration_GivesUnavailable_NotCrash(string? connection)
    {
        using var initializer = Create(connection);

        await initializer.StartAsync(CancellationToken.None);
        await Assert.ThrowsAsync<StorageUnavailableException>(() => initializer.GetContainerAsync(CancellationToken.None));

        Assert.Equal(StorageHealth.Unavailable, initializer.Status);
        var health = await new CosmosUserDataRepository(initializer).CheckHealthAsync(CancellationToken.None);
        Assert.Equal(StorageOptions.Cosmos, health.Storage);
        Assert.Equal(StorageHealth.Unavailable, health.Status);
    }

    [Fact]
    public async Task Repository_WithUnavailableStorage_ThrowsStorageUnavailable()
    {
        using var initializer = Create(null);
        var repository = new CosmosUserDataRepository(initializer);

        await Assert.ThrowsAsync<StorageUnavailableException>(() => repository.LoadAggregateAsync("u", CancellationToken.None));
        await Assert.ThrowsAsync<StorageUnavailableException>(() =>
            repository.SaveChangesAsync("u", new ChangeSet { Profile = new Shared.Models.UserProfile { Id = "p" } }, CancellationToken.None));
    }

    [Fact]
    public async Task Retry_HappensAtMostEvery30Seconds()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        using var initializer = Create(null, clock);

        await Assert.ThrowsAsync<StorageUnavailableException>(() => initializer.GetContainerAsync(CancellationToken.None));
        clock.Advance(TimeSpan.FromSeconds(5));
        await Assert.ThrowsAsync<StorageUnavailableException>(() => initializer.GetContainerAsync(CancellationToken.None));
        clock.Advance(TimeSpan.FromSeconds(31));
        await Assert.ThrowsAsync<StorageUnavailableException>(() => initializer.GetContainerAsync(CancellationToken.None));
    }
}
