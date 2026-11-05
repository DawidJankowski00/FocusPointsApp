using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Services;

namespace FocusPoints.Mobile.Core.Services;

/// <summary>
/// Migawka stanu w RAM dla AccessibilityService: bez I/O i bez blokad, bo każde zdarzenie
/// okna trafia tu z wątku głównego usługi. Czas zawsze szacujemy według zegara serwera.
/// </summary>
public sealed class InMemoryBlockState(TimeProvider timeProvider)
{
    private static readonly TimeSpan InterceptDebounce = TimeSpan.FromMilliseconds(800);

    private sealed record Snapshot(UserStateResponse? State, TimeSpan ServerClockOffset);

    private sealed record Intercept(string PackageName, DateTimeOffset At);

    private volatile Snapshot _snapshot = new(null, TimeSpan.Zero);
    private volatile Intercept? _lastIntercept;

    /// <summary>Jedna instancja procesu, wspólna dla UI i usługi uruchamianej przez system.</summary>
    public static InMemoryBlockState Current { get; } = new(TimeProvider.System);

    public event EventHandler? StateChanged;

    public UserStateResponse? LatestState => _snapshot.State;

    public TimeSpan ServerClockOffset => _snapshot.ServerClockOffset;

    public DateTime EstimatedServerUtcNow => timeProvider.GetUtcNow().UtcDateTime + _snapshot.ServerClockOffset;

    /// <summary>Tylko dla świeżej odpowiedzi serwera: przelicza offset zegara.</summary>
    public void UpdateFromState(UserStateResponse? state)
    {
        var offset = state is null ? TimeSpan.Zero : state.ServerUtcNow - timeProvider.GetUtcNow().UtcDateTime;
        Replace(new Snapshot(state, offset));
    }

    /// <summary>
    /// Hydratacja z cache: używa zapisanego offsetu. Przeliczenie go ze starego ServerUtcNow cofnęłoby
    /// szacowany zegar o wiek cache i wygasłe odblokowania znów wyglądałyby na aktywne.
    /// </summary>
    public void RestoreFromCache(UserStateResponse state, TimeSpan serverClockOffset) =>
        Replace(new Snapshot(state, serverClockOffset));

    public bool TryMatchBlockedPackage(string packageName, out BlockedTarget? blockedTarget)
    {
        var state = _snapshot.State;
        if (state is null)
        {
            blockedTarget = null;
            return false;
        }

        return BlockEvaluator.TryFindBlockedPackage(packageName, state, EstimatedServerUtcNow, out blockedTarget);
    }

    /// <summary>Jedna animacja otwierania okna daje kilka zdarzeń: ekran blokady uruchamiamy raz.</summary>
    public bool ShouldIntercept(string packageName)
    {
        var now = timeProvider.GetUtcNow();
        var last = _lastIntercept;
        if (last is not null && last.PackageName == packageName && now - last.At < InterceptDebounce)
        {
            return false;
        }

        _lastIntercept = new Intercept(packageName, now);
        return true;
    }

    private void Replace(Snapshot snapshot)
    {
        _snapshot = snapshot;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
