namespace FocusPoints.Mobile.Core.Services;

public sealed record BlockedAppIntercept(string PackageName, string TargetId, string TargetName);

/// <summary>Przekazuje przechwycony pakiet do UI; zapamiętuje go na czas zimnego startu aplikacji.</summary>
public sealed class LockOverlayCoordinator
{
    public BlockedAppIntercept? PendingIntercept { get; private set; }

    public event EventHandler? InterceptTriggered;

    public void TriggerIntercept(BlockedAppIntercept intercept)
    {
        PendingIntercept = intercept;
        InterceptTriggered?.Invoke(this, EventArgs.Empty);
    }

    public BlockedAppIntercept? TakePendingIntercept()
    {
        var pending = PendingIntercept;
        PendingIntercept = null;
        return pending;
    }
}
