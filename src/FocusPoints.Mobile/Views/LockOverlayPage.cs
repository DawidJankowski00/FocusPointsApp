using FocusPoints.Mobile.Core.ViewModels;
using FocusPoints.Mobile.Views.Components;
using FocusPoints.Shared;

namespace FocusPoints.Mobile.Views;

/// <summary>Pełnoekranowa blokada. Przycisk Wstecz nigdy nie wraca do zablokowanej aplikacji.</summary>
public sealed class LockOverlayPage : ContentPage
{
    private readonly LockOverlayViewModel _viewModel;
    private readonly Label _title = UiTheme.Title(string.Empty);
    private readonly Label _points = UiTheme.Heading(string.Empty);
    private readonly Label _debt = UiTheme.Body("💀 Masz dług punktowy: najpierw odpracuj go zadaniami.", UiTheme.DebtText);
    private readonly Label _scope = UiTheme.Muted("Zakup odblokuje na ten czas wszystkie aplikacje.");
    private readonly Label _error = UiTheme.Body(null, UiTheme.DebtText);
    private readonly Button _buy5 = UiTheme.PrimaryButton("5 min (-10 pkt)");
    private readonly Button _buy15 = UiTheme.PrimaryButton("15 min (-30 pkt)");
    private readonly Button _buy30 = UiTheme.PrimaryButton("30 min (-60 pkt)");

    public LockOverlayPage(LockOverlayViewModel viewModel)
    {
        _viewModel = viewModel;
        Shell.SetNavBarIsVisible(this, false);

        _buy5.Command = viewModel.Buy5MinutesCommand;
        _buy15.Command = viewModel.Buy15MinutesCommand;
        _buy30.Command = viewModel.Buy30MinutesCommand;

        var goToTasks = UiTheme.SuccessButton("Wróć do Zadań i zdobądź punkty");
        goToTasks.Command = viewModel.GoToTasksCommand;
        var goHome = UiTheme.SecondaryButton("Ekran główny telefonu");
        goHome.Command = viewModel.GoToHomeScreenCommand;

        var stack = UiTheme.Stack(14);
        stack.Padding = new Thickness(20, 48);
        stack.Add(_title);
        stack.Add(_points);
        stack.Add(_debt);
        stack.Add(_scope);
        stack.Add(_buy5);
        stack.Add(_buy15);
        stack.Add(_buy30);
        stack.Add(_error);
        stack.Add(goToTasks);
        stack.Add(goHome);
        UiTheme.Style(this, new ScrollView { Content = stack });

        viewModel.PropertyChanged += (_, _) => Render();
        Render();
    }

    protected override bool OnBackButtonPressed()
    {
        _viewModel.GoToTasksCommand.Execute(null);
        return true;
    }

    private void Render()
    {
        _title.Text = $"🔒 {_viewModel.BlockedAppName}: dostęp zablokowany";
        _points.Text = $"Saldo: {_viewModel.CurrentPoints} pkt";
        _debt.IsVisible = _viewModel.HasPointDebt;
        _scope.IsVisible = _viewModel.TargetId == FocusConstants.GlobalTargetId;
        _error.Text = _viewModel.ErrorMessage;
        _error.IsVisible = !string.IsNullOrEmpty(_viewModel.ErrorMessage);
        _buy5.IsEnabled = !_viewModel.IsBusy && _viewModel.CanBuy(5);
        _buy15.IsEnabled = !_viewModel.IsBusy && _viewModel.CanBuy(15);
        _buy30.IsEnabled = !_viewModel.IsBusy && _viewModel.CanBuy(30);
    }
}
