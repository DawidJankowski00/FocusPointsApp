using FocusPoints.Api.Functions;
using FocusPoints.Api.Realtime;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using Microsoft.AspNetCore.Http;

namespace FocusPoints.Tests.Api;

public sealed class NegotiateFunctionTests : IDisposable
{
    private readonly FunctionTestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Local_ReturnsDisabled()
    {
        var function = new NegotiateFunction(_host.Users, new NoOpRealtimeNotifier());

        var response = FunctionTestHost.Read<NegotiateResponse>(await function.Run(FunctionTestHost.Request()));

        Assert.False(response.Enabled);
        Assert.Null(response.Url);
        Assert.Null(response.AccessToken);
    }

    [Fact]
    public async Task WithoutToken_IsRejected()
    {
        var function = new NegotiateFunction(_host.Users, new NoOpRealtimeNotifier());
        var ex = await Assert.ThrowsAsync<FocusDomainException>(() => function.Run(new DefaultHttpContext().Request));
        Assert.Equal(ErrorCodes.Unauthenticated, ex.ErrorCode);
    }
}
