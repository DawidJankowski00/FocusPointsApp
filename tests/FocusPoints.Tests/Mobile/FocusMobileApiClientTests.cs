using System.Net;
using FocusPoints.Mobile.Core.Services;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using static FocusPoints.Tests.Mobile.MobileTestHost;

namespace FocusPoints.Tests.Mobile;

public sealed class FocusMobileApiClientTests : IDisposable
{
    private readonly MobileTestHost _host = new();

    public void Dispose() => _host.Dispose();

    private void Reply(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        _host.Handler.Respond = request => Task.FromResult(respond(request));

    [Fact]
    public async Task CompleteTask_SendsBearer_AndAppliesStateWithoutExtraGet()
    {
        await _host.SignInAsync("token-1");
        var state = _host.NewState(points: 60);
        Reply(_ => StubHandler.Json(new ActionResponse(state, 20, "Ukończono")));

        var response = await _host.Api.CompleteTaskAsync("task_1");

        Assert.Equal(20, response.PointsDelta);
        var request = Assert.Single(_host.Handler.Requests);
        Assert.Equal("/api/tasks/task_1/complete", request.Path);
        Assert.Equal("Bearer token-1", request.Authorization);
        Assert.Equal(60, _host.BlockState.LatestState!.Profile.CurrentPoints);
        Assert.Equal(60, (await _host.Cache.GetStateAsync())!.State.Profile.CurrentPoints);
    }

    [Fact]
    public async Task ApiError_IsParsed()
    {
        await _host.SignInAsync();
        Reply(_ => StubHandler.Error(HttpStatusCode.Conflict, ErrorCodes.InsufficientPoints, "Za mało punktów."));

        var ex = await Assert.ThrowsAsync<MobileApiException>(() => _host.Api.PurchaseUnlockAsync("global", 5));

        Assert.Equal(ErrorCodes.InsufficientPoints, ex.ErrorCode);
        Assert.Equal("Za mało punktów.", ex.Message);
        Assert.False(ex.IsNetworkError);
    }

    [Fact]
    public async Task Purchase_SendsContractBody()
    {
        await _host.SignInAsync();
        Reply(_ => StubHandler.Json(new ActionResponse(_host.NewState(), -10, "OK")));

        await _host.Api.PurchaseUnlockAsync("global", 5);

        var request = Assert.Single(_host.Handler.Requests);
        Assert.Equal("/api/unlocks/purchase", request.Path);
        Assert.Equal("""{"targetId":"global","minutes":5}""", request.Body);
    }

    [Fact]
    public async Task NoNetwork_GivesPolishMessage()
    {
        await _host.SignInAsync();
        _host.Handler.Respond = _ => throw new HttpRequestException("refused");

        var ex = await Assert.ThrowsAsync<MobileApiException>(() => _host.Api.GetStateAsync());

        Assert.True(ex.IsNetworkError);
        Assert.Contains("Brak połączenia", ex.Message, StringComparison.Ordinal);
    }

    // AndroidMessageHandler przy odmowie połączenia zgłasza WebException, a nie HttpRequestException.
    [Fact]
    public async Task AndroidConnectFailure_IsANetworkError()
    {
        await _host.SignInAsync();
#pragma warning disable SYSLIB0014 // Typ, który naprawdę zgłasza handler na Androidzie.
        _host.Handler.Respond = _ => throw new WebException("Connection refused", WebExceptionStatus.ConnectFailure);
#pragma warning restore SYSLIB0014

        var ex = await Assert.ThrowsAsync<MobileApiException>(() => _host.Api.GetStateAsync());

        Assert.True(ex.IsNetworkError);
    }

    [Fact]
    public async Task Timeout_IsANetworkError()
    {
        await _host.SignInAsync();
        _host.Handler.Respond = _ => throw new TaskCanceledException();

        var ex = await Assert.ThrowsAsync<MobileApiException>(() => _host.Api.GetStateAsync());

        Assert.True(ex.IsNetworkError);
    }

    [Fact]
    public async Task Unauthorized_ClearsSessionAndState()
    {
        await _host.SignInAsync();
        await _host.Cache.SaveStateAsync(_host.NewState(), TimeSpan.Zero);
        _host.BlockState.UpdateFromState(_host.NewState());
        Reply(_ => StubHandler.Error(HttpStatusCode.Unauthorized, ErrorCodes.Unauthenticated, "x"));

        var ex = await Assert.ThrowsAsync<MobileApiException>(() => _host.Api.GetStateAsync());

        Assert.Equal(ErrorCodes.Unauthenticated, ex.ErrorCode);
        Assert.Null(await _host.Cache.GetSessionAsync());
        Assert.Null(_host.BlockState.LatestState);
    }

    [Fact]
    public async Task NonJsonError_IsHandled()
    {
        await _host.SignInAsync();
        Reply(_ => new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("<html>") });

        var ex = await Assert.ThrowsAsync<MobileApiException>(() => _host.Api.GetStateAsync());

        Assert.Contains("502", ex.Message, StringComparison.Ordinal);
    }

    private HttpResponseMessage LoginResponder(HttpRequestMessage request, string profileTimeZone)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path.EndsWith("/dev/login", StringComparison.Ordinal))
        {
            return StubHandler.Json(new DevLoginResponse("tok", "dev_1", "a@b.c", Start.UtcDateTime.AddDays(30)));
        }

        return path.EndsWith("/settings", StringComparison.Ordinal)
            ? StubHandler.Json(new ActionResponse(_host.NewState(), 0, "OK"))
            : StubHandler.Json(_host.NewState(timeZoneId: profileTimeZone));
    }

    [Fact]
    public async Task Login_SavesSession_FetchesState_AndSendsDeviceTimeZoneForNewProfile()
    {
        Reply(request => LoginResponder(request, "UTC"));

        await _host.Api.LoginLocalDevAsync(" a@b.c ");

        Assert.Equal("tok", (await _host.Api.GetValidSessionAsync())!.Token);
        Assert.Equal(["/api/dev/login", "/api/state", "/api/settings"], _host.Handler.Requests.Select(r => r.Path));
        Assert.Null(_host.Handler.Requests[0].Authorization);
        Assert.Contains("Europe/Warsaw", _host.Handler.Requests[2].Body!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_KeepsExistingTimeZone()
    {
        Reply(request => LoginResponder(request, "Europe/Warsaw"));

        await _host.Api.LoginLocalDevAsync("a@b.c");

        Assert.Equal(2, _host.Handler.Requests.Count);
    }

    [Fact]
    public async Task ExpiredSession_IsTreatedAsNone()
    {
        await _host.SignInAsync();
        _host.Clock.Advance(TimeSpan.FromDays(31));

        Assert.Null(await _host.Api.GetValidSessionAsync());
    }

    [Fact]
    public async Task ApiBaseUrl_DefaultsThenUsesSavedValue()
    {
        Assert.Equal("http://api.test/api", await _host.Api.GetApiBaseUrlAsync());

        await _host.Api.SetApiBaseUrlAsync(" http://inny:7071/api/ ");

        Assert.Equal("http://inny:7071/api", await _host.Api.GetApiBaseUrlAsync());
        Reply(_ => StubHandler.Json(new HealthResponse("ok", "InMemory", "ok", "LocalDev", "HeuristicLocal", false, Start.UtcDateTime, "1.0.0")));
        Assert.Equal("ok", (await _host.Api.CheckHealthAsync()).Status);
    }
}
