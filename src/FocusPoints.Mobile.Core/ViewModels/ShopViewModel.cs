using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using FocusPoints.Mobile.Core.Services;
using FocusPoints.Shared;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Services;

namespace FocusPoints.Mobile.Core.ViewModels;

public sealed record PurchaseOption(string Id, string Label)
{
    public override string ToString() => Label;
}

public sealed record UnlockRow(string Id, string Label, string Remaining, string? AndroidPackageName);

public sealed partial class ShopViewModel : ViewModelBase, IDisposable
{
    private readonly FocusMobileApiClient _api;
    private readonly InMemoryBlockState _blockState;
    private readonly IPlatformBlockerService _platform;
    private readonly IMainThreadDispatcher _dispatcher;

    [ObservableProperty]
    private int _currentPoints;

    [ObservableProperty]
    private bool _hasPointDebt;

    [ObservableProperty]
    private IReadOnlyList<PurchaseOption> _options = [];

    [ObservableProperty]
    private string _selectedTargetId = FocusConstants.GlobalTargetId;

    [ObservableProperty]
    private int? _customMinutes = 10;

    [ObservableProperty]
    private IReadOnlyList<UnlockRow> _activeUnlocks = [];

    public ShopViewModel(FocusMobileApiClient api, InMemoryBlockState blockState, IPlatformBlockerService platform, IMainThreadDispatcher dispatcher)
    {
        _api = api;
        _blockState = blockState;
        _platform = platform;
        _dispatcher = dispatcher;
        _blockState.StateChanged += OnStateChanged;
        ApplyState();
    }

    public static string CostLabel(int minutes) => $"{minutes} min (-{PointsCalculator.CalculateUnlockCost(minutes)} pkt)";

    /// <summary>Powód, dla którego zakup jest niemożliwy, albo null. Serwer i tak sprawdza to samo.</summary>
    public string? PurchaseBlocker(int? minutes)
    {
        if (minutes is not (>= FocusConstants.UnlockMinutesMin and <= FocusConstants.UnlockMinutesMax))
        {
            return $"Podaj od {FocusConstants.UnlockMinutesMin} do {FocusConstants.UnlockMinutesMax} minut.";
        }

        if (HasPointDebt)
        {
            return "Masz dług punktowy: najpierw odpracuj go zadaniami.";
        }

        var missing = PointsCalculator.CalculateUnlockCost(minutes.Value) - CurrentPoints;
        return missing > 0 ? $"Brakuje {missing} pkt." : null;
    }

    public Task BuyAsync(int minutes) =>
        RunAsync(async () => StatusMessage = (await _api.PurchaseUnlockAsync(SelectedTargetId, minutes)).Message);

    public bool LaunchApp(string packageName) => _platform.TryLaunchPackage(packageName);

    /// <summary>Odliczanie: strona wywołuje co sekundę, gdy jest widoczna.</summary>
    public void Tick() => ApplyUnlocks();

    public void Dispose() => _blockState.StateChanged -= OnStateChanged;

    private void OnStateChanged(object? sender, EventArgs e) => _dispatcher.Post(ApplyState);

    private void ApplyState()
    {
        var state = _blockState.LatestState;
        CurrentPoints = state?.Profile.CurrentPoints ?? 0;
        HasPointDebt = state?.HasPointDebt ?? false;

        Options =
        [
            new PurchaseOption(FocusConstants.GlobalTargetId, "🌐 Wszystkie blokady"),
            .. (state?.BlockedTargets ?? []).Where(target => target.IsEnabled).Select(target => new PurchaseOption(target.Id, $"🔒 {target.Name}")),
        ];

        if (!Options.Any(option => option.Id == SelectedTargetId))
        {
            SelectedTargetId = FocusConstants.GlobalTargetId;
        }

        ApplyUnlocks();
    }

    private void ApplyUnlocks()
    {
        var state = _blockState.LatestState;
        var now = _blockState.EstimatedServerUtcNow;

        var rows = (state?.ActiveUnlocks ?? [])
            .Where(session => session.ExpiresAtUtc > now)
            .Select(session => ToRow(session, state!.BlockedTargets, now))
            .ToList();

        // Odliczanie działa co sekundę: bez zmian nie budzimy widoku.
        if (!rows.SequenceEqual(ActiveUnlocks))
        {
            ActiveUnlocks = rows;
        }
    }

    private static UnlockRow ToRow(UnlockSession session, List<BlockedTarget> targets, DateTime now)
    {
        var target = targets.Find(candidate => candidate.Id == session.TargetId);
        var label = session.TargetId == FocusConstants.GlobalTargetId ? "🌐 Wszystkie blokady" : target?.Name ?? "Usunięta blokada";
        return new UnlockRow(session.Id, label, FormatRemaining(session.ExpiresAtUtc - now), target?.AndroidPackageName);
    }

    public static string FormatRemaining(TimeSpan remaining)
    {
        var totalSeconds = (long)Math.Max(0, Math.Ceiling(remaining.TotalSeconds));
        var time = TimeSpan.FromSeconds(totalSeconds);
        return time.TotalHours >= 1
            ? ((int)time.TotalHours).ToString(CultureInfo.InvariantCulture) + time.ToString(@"\:mm\:ss", CultureInfo.InvariantCulture)
            : ((int)time.TotalMinutes).ToString(CultureInfo.InvariantCulture) + time.ToString(@"\:ss", CultureInfo.InvariantCulture);
    }
}
