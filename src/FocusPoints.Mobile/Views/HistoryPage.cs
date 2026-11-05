using System.Globalization;
using FocusPoints.Mobile.Core.ViewModels;
using FocusPoints.Mobile.Views.Components;

namespace FocusPoints.Mobile.Views;

public sealed class HistoryPage : ContentPage
{
    private readonly HistoryViewModel _viewModel;
    private readonly Label _error = UiTheme.Body(null, UiTheme.DebtText);
    private readonly VerticalStackLayout _entries = UiTheme.Stack(6);

    public HistoryPage(HistoryViewModel viewModel)
    {
        _viewModel = viewModel;

        var stack = UiTheme.Stack(12);
        stack.Padding = 16;
        stack.Add(_error);
        stack.Add(_entries);
        UiTheme.Style(this, new ScrollView { Content = stack }, "Historia punktów");

        viewModel.PropertyChanged += (_, _) => Dispatcher.Dispatch(Render);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadCommand.ExecuteAsync(null);
    }

    private void Render()
    {
        _error.Text = _viewModel.ErrorMessage;
        _error.IsVisible = !string.IsNullOrEmpty(_viewModel.ErrorMessage);

        _entries.Clear();
        if (_viewModel.Entries.Count == 0 && !_viewModel.IsBusy)
        {
            _entries.Add(UiTheme.Muted("Brak operacji z ostatnich 7 dni."));
        }

        foreach (var entry in _viewModel.Entries)
        {
            var column = UiTheme.Stack(2);
            column.Add(UiTheme.Body($"{HistoryViewModel.IconFor(entry.Type)} {entry.Description}"));
            column.Add(UiTheme.Body(
                $"{entry.PointsDelta:+#;-#;0} pkt • saldo {entry.BalanceAfter}",
                entry.PointsDelta < 0 ? UiTheme.DebtText : Color.FromArgb("#6EE7B7")));
            column.Add(UiTheme.Muted(entry.CreatedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)));
            _entries.Add(UiTheme.Card(column));
        }
    }
}
