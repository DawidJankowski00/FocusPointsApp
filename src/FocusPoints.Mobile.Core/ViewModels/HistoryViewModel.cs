using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FocusPoints.Mobile.Core.Services;
using FocusPoints.Shared.Models;

namespace FocusPoints.Mobile.Core.ViewModels;

public sealed partial class HistoryViewModel(FocusMobileApiClient api) : ViewModelBase
{
    private const int HistoryDays = 7;

    [ObservableProperty]
    private IReadOnlyList<LedgerEntry> _entries = [];

    public static string IconFor(LedgerEntryType type) => type switch
    {
        LedgerEntryType.TaskCompleted or LedgerEntryType.SubtaskCompleted => "✅",
        LedgerEntryType.ProjectBonus => "🏆",
        LedgerEntryType.UnlockPurchased => "🔓",
        LedgerEntryType.WeekendBankDeposit or LedgerEntryType.WeekendBankRelease => "🏦",
        LedgerEntryType.Penalty => "💀",
        LedgerEntryType.DailyPointsExpired => "🌙",
        _ => "•",
    };

    [RelayCommand]
    private async Task LoadAsync() => await RunAsync(async () => Entries = (await api.GetHistoryAsync(HistoryDays)).Entries);
}
