using FocusPoints.Api.Configuration;
using FocusPoints.Api.Data;
using FocusPoints.Api.Http;
using FocusPoints.Shared.Errors;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FocusPoints.Tests.Api;

public class ErrorHandlingTests
{
    [Theory]
    [InlineData(ErrorCodes.ValidationFailed, 400)]
    [InlineData(ErrorCodes.InvalidJson, 400)]
    [InlineData(ErrorCodes.InvalidTimezone, 400)]
    [InlineData(ErrorCodes.Unauthenticated, 401)]
    [InlineData(ErrorCodes.TaskNotFound, 404)]
    [InlineData(ErrorCodes.SubtaskNotFound, 404)]
    [InlineData(ErrorCodes.TargetNotFound, 404)]
    [InlineData(ErrorCodes.TaskAlreadyCompleted, 409)]
    [InlineData(ErrorCodes.SubtaskAlreadyCompleted, 409)]
    [InlineData(ErrorCodes.ProjectHasSubtasks, 409)]
    [InlineData(ErrorCodes.InsufficientPoints, 409)]
    [InlineData(ErrorCodes.PointDebtActive, 409)]
    [InlineData(ErrorCodes.TargetDisabled, 409)]
    [InlineData(ErrorCodes.LimitExceeded, 409)]
    [InlineData(ErrorCodes.ConcurrencyConflict, 409)]
    [InlineData(ErrorCodes.StorageUnavailable, 503)]
    [InlineData(ErrorCodes.InternalError, 500)]
    public void DomainException_MapsToContractStatus(string code, int status)
    {
        var (mapped, error) = ErrorMapper.Map(new FocusDomainException(code, "Treść"), "c1");

        Assert.Equal(status, mapped);
        Assert.Equal(code, error.ErrorCode);
        Assert.Equal("Treść", error.Message);
        Assert.Equal("c1", error.CorrelationId);
    }

    [Fact]
    public void ConcurrencyConflict_MapsTo409()
    {
        var (status, error) = ErrorMapper.Map(new ConcurrencyConflictException(), null);
        Assert.Equal(409, status);
        Assert.Equal(ErrorCodes.ConcurrencyConflict, error.ErrorCode);
    }

    [Fact]
    public void StorageUnavailable_MapsTo503()
    {
        var (status, error) = ErrorMapper.Map(new StorageUnavailableException(), null);
        Assert.Equal(503, status);
        Assert.Equal(ErrorCodes.StorageUnavailable, error.ErrorCode);
    }

    [Fact]
    public void UnknownException_MapsTo500_WithoutLeakingDetails()
    {
        var (status, error) = ErrorMapper.Map(new InvalidOperationException("sekret"), "c1");
        Assert.Equal(500, status);
        Assert.Equal(ErrorCodes.InternalError, error.ErrorCode);
        Assert.DoesNotContain("sekret", error.Message, StringComparison.Ordinal);
    }

    private static T Resolve<T>(params (string Key, string Value)[] values)
        where T : class
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(v => v.Key, v => (string?)v.Value))
            .Build();
        using var provider = new ServiceCollection().AddFocusOptions(configuration).BuildServiceProvider();
        return provider.GetRequiredService<IOptions<T>>().Value;
    }

    [Fact]
    public void LocalDev_WithoutSigningKey_FailsValidation()
    {
        var ex = Assert.Throws<OptionsValidationException>(() => Resolve<AuthOptions>(("Auth:Mode", "LocalDev")));
        Assert.Contains("LocalJwtSigningKey", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LocalDev_WithLongKey_IsValid() =>
        Assert.NotNull(Resolve<AuthOptions>(("Auth:Mode", "LocalDev"), ("Auth:LocalJwtSigningKey", new string('k', 32))));

    [Fact]
    public void EntraId_RequiresAuthorityAndAudience() =>
        Assert.Throws<OptionsValidationException>(() => Resolve<AuthOptions>(("Auth:Mode", "EntraId")));

    [Fact]
    public void UnknownStorageProvider_FailsValidation()
    {
        var ex = Assert.Throws<OptionsValidationException>(() => Resolve<StorageOptions>(("Storage:Provider", "Foo")));
        Assert.Contains("Storage:Provider", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void InMemoryPath_ExpandsEnvironmentVariables()
    {
        Environment.SetEnvironmentVariable("FP_TEST_DIR", "C:/fp");
        var options = new StorageOptions { InMemoryFilePath = "%FP_TEST_DIR%/x.json" };
        Assert.Equal("C:/fp/x.json", options.ResolvedInMemoryFilePath);
    }
}
