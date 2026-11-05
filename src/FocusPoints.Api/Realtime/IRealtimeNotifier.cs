using FocusPoints.Shared.Contracts;

namespace FocusPoints.Api.Realtime;

public interface IRealtimeNotifier
{
    bool IsEnabled { get; }

    Task NotifyStateChangedAsync(string userId, CancellationToken ct);

    /// <summary>Dane połączenia dla klienta; przy wyłączonym realtime klienci odpytują API.</summary>
    NegotiateResponse Negotiate(string userId);
}

/// <summary>Lokalnie klienci synchronizują się odpytywaniem (Chrome: alarm co 1 min, Android: przy wznowieniu i co 60 s).</summary>
public sealed class NoOpRealtimeNotifier : IRealtimeNotifier
{
    public bool IsEnabled => false;

    public Task NotifyStateChangedAsync(string userId, CancellationToken ct) => Task.CompletedTask;

    public NegotiateResponse Negotiate(string userId) => new(false, null, null);
}
