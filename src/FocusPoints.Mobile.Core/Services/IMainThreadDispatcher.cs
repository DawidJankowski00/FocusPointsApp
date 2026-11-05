namespace FocusPoints.Mobile.Core.Services;

/// <summary>Abstrakcja wątku głównego: ViewModele są testowane bez Microsoft.Maui.</summary>
public interface IMainThreadDispatcher
{
    void Post(Action action);
}

public sealed class InlineMainThreadDispatcher : IMainThreadDispatcher
{
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        action();
    }
}
