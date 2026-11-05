using FocusPoints.Api.Functions;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;

namespace FocusPoints.Tests.Api;

public sealed class StateFunctionsTests : IDisposable
{
    private readonly FunctionTestHost _host = new();
    private readonly StateFunctions _functions;

    public StateFunctionsTests() => _functions = new StateFunctions(_host.Users, _host.Workspace, _host.Repository, _host.Clock);

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task GetState_NewUser_HasZeroPoints()
    {
        var state = FunctionTestHost.Read<UserStateResponse>(await _functions.GetState(FunctionTestHost.Request(), CancellationToken.None));
        Assert.Equal(0, state.Profile.CurrentPoints);
        Assert.Equal("dev_test", state.Profile.UserId);
    }

    [Fact]
    public async Task UpdateSettings_ChangesOnlyGivenFields()
    {
        var response = FunctionTestHost.Read<ActionResponse>(await _functions.UpdateSettings(
            FunctionTestHost.Request("""{"timeZoneId":"Europe/Warsaw","rolloverMode":"WeekendHalfBank"}"""),
            CancellationToken.None));

        Assert.Equal("Europe/Warsaw", response.State.Profile.TimeZoneId);
        Assert.Equal(RolloverMode.WeekendHalfBank, response.State.Profile.RolloverMode);
        Assert.True(response.State.Profile.AllowNegativeBalance);

        var state = FunctionTestHost.Read<UserStateResponse>(await _functions.GetState(FunctionTestHost.Request(), CancellationToken.None));
        Assert.Equal("Europe/Warsaw", state.Profile.TimeZoneId);
    }

    [Fact]
    public async Task UpdateSettings_UnknownTimeZone_Fails()
    {
        var ex = await Assert.ThrowsAsync<FocusDomainException>(() =>
            _functions.UpdateSettings(FunctionTestHost.Request("""{"timeZoneId":"Nie/Istnieje"}"""), CancellationToken.None));
        Assert.Equal(ErrorCodes.InvalidTimezone, ex.ErrorCode);
    }

    [Fact]
    public async Task UpdateSettings_BadJson_Fails()
    {
        var ex = await Assert.ThrowsAsync<FocusDomainException>(() =>
            _functions.UpdateSettings(FunctionTestHost.Request("nie json"), CancellationToken.None));
        Assert.Equal(ErrorCodes.InvalidJson, ex.ErrorCode);
    }

    [Theory]
    [InlineData("?days=0")]
    [InlineData("?days=31")]
    [InlineData("?days=abc")]
    public async Task History_DaysOutOfRange_Fails(string query)
    {
        var ex = await Assert.ThrowsAsync<FocusDomainException>(() =>
            _functions.GetHistory(FunctionTestHost.Request(query: query), CancellationToken.None));
        Assert.Equal(ErrorCodes.ValidationFailed, ex.ErrorCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("?days=30")]
    public async Task History_ValidDays_ReturnsEmptyForNewUser(string? query)
    {
        var history = FunctionTestHost.Read<HistoryResponse>(await _functions.GetHistory(FunctionTestHost.Request(query: query), CancellationToken.None));
        Assert.Empty(history.Entries);
    }
}
