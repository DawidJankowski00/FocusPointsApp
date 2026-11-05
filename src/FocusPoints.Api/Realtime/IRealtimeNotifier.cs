namespace FocusPoints.Api.Realtime;

public interface IRealtimeNotifier
{
    Task NotifyStateChangedAsync(string userId, CancellationToken ct);
}

/// <summary>Lokalnie klienci synchronizują się odpytywaniem, więc nie ma czego wysyłać.</summary>
public sealed class NoOpRealtimeNotifier : IRealtimeNotifier
{
    public Task NotifyStateChangedAsync(string userId, CancellationToken ct) => Task.CompletedTask;
}
