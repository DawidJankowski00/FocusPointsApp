using FocusPoints.Mobile.Core.ViewModels;
using FocusPoints.Mobile.Views.Components;
using FocusPoints.Shared.Models;

namespace FocusPoints.Mobile.Views;

public sealed class SettingsPage : ContentPage
{
    private readonly SettingsViewModel _viewModel;
    private readonly Label _blockerStatus = UiTheme.Heading(string.Empty);
    private readonly Button _openAccessibility = UiTheme.PrimaryButton("Otwórz Ustawienia Ułatwień Dostępu");
    private readonly Entry _apiUrl = UiTheme.Entry("Adres API", Keyboard.Url);
    private readonly Label _health = UiTheme.Body(null, Color.FromArgb("#6EE7B7"));
    private readonly VerticalStackLayout _signedOut = UiTheme.Stack();
    private readonly VerticalStackLayout _signedIn = UiTheme.Stack();
    private readonly Entry _email = UiTheme.Entry("Adres e-mail", Keyboard.Email);
    private readonly Label _account = UiTheme.Body();
    private readonly Label _error = UiTheme.Body(null, UiTheme.DebtText);
    private readonly Label _status = UiTheme.Body(null, Color.FromArgb("#6EE7B7"));
    private readonly Button _dailyReset = UiTheme.SecondaryButton("Daily Reset");
    private readonly Button _weekendBank = UiTheme.SecondaryButton("Weekend Half-Bank");
    private readonly Label _rolloverDescription = UiTheme.Muted();
    private readonly Switch _allowDebt = new();
    private readonly Label _timeZone = UiTheme.Muted();
    private readonly VerticalStackLayout _accountSettings = UiTheme.Stack();

    public SettingsPage(SettingsViewModel viewModel)
    {
        _viewModel = viewModel;

        _openAccessibility.Command = viewModel.OpenAccessibilitySettingsCommand;
        _apiUrl.TextChanged += (_, e) => viewModel.ApiBaseUrl = e.NewTextValue ?? string.Empty;
        _email.TextChanged += (_, e) => viewModel.Email = e.NewTextValue ?? string.Empty;

        var check = UiTheme.SecondaryButton("Sprawdź połączenie");
        check.Command = viewModel.CheckConnectionCommand;
        var login = UiTheme.PrimaryButton("Zaloguj (LocalDev)");
        login.Command = viewModel.LoginCommand;
        var logout = UiTheme.SecondaryButton("Wyloguj");
        logout.Command = viewModel.LogoutCommand;
        var history = UiTheme.SecondaryButton("Historia punktów");
        history.Command = viewModel.OpenHistoryCommand;

        _signedOut.Add(_email);
        _signedOut.Add(login);
        _signedIn.Add(_account);
        _signedIn.Add(logout);

        _dailyReset.Clicked += (_, _) => _ = viewModel.SetRolloverModeAsync(RolloverMode.DailyReset);
        _weekendBank.Clicked += (_, _) => _ = viewModel.SetRolloverModeAsync(RolloverMode.WeekendHalfBank);
        _allowDebt.Toggled += (_, e) => _ = viewModel.SetAllowNegativeBalanceAsync(e.Value);

        var modes = new HorizontalStackLayout { Spacing = 8 };
        modes.Add(_dailyReset);
        modes.Add(_weekendBank);

        var debtRow = new HorizontalStackLayout { Spacing = 8 };
        debtRow.Add(_allowDebt);
        debtRow.Add(new Label { Text = "Pozwól na Dług Punktowy (do -100 pkt)", TextColor = UiTheme.Text, VerticalOptions = LayoutOptions.Center });

        _accountSettings.Add(UiTheme.Heading("Wygasanie punktów"));
        _accountSettings.Add(modes);
        _accountSettings.Add(_rolloverDescription);
        _accountSettings.Add(debtRow);
        _accountSettings.Add(_timeZone);
        _accountSettings.Add(history);

        var stack = UiTheme.Stack(14);
        stack.Padding = 16;
        stack.Add(UiTheme.Title("Ustawienia"));
        stack.Add(UiTheme.Card(Column(_blockerStatus, _openAccessibility)));
        stack.Add(UiTheme.Card(Column(UiTheme.Heading("Połączenie z API"), _apiUrl, check, _health)));
        stack.Add(UiTheme.Card(Column(UiTheme.Heading("Konto"), _signedOut, _signedIn)));
        stack.Add(_error);
        stack.Add(_status);
        stack.Add(UiTheme.Card(_accountSettings));
        UiTheme.Style(this, new ScrollView { Content = stack }, "Ustawienia");

        viewModel.PropertyChanged += (_, _) => Dispatcher.Dispatch(Render);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.OnAppearingAsync();
        Render();
    }

    private static VerticalStackLayout Column(params View[] views)
    {
        var column = UiTheme.Stack();
        foreach (var view in views)
        {
            column.Add(view);
        }

        return column;
    }

    private void Render()
    {
        var vm = _viewModel;
        _blockerStatus.Text = vm.IsBlockerEnabled ? "✅ Bloker aplikacji jest AKTYWNY" : "⚠️ Bloker aplikacji NIE DZIAŁA. Włącz FocusPoints w Ułatwieniach dostępu; jeśli już jest włączone, wyłącz je i włącz ponownie.";
        _blockerStatus.TextColor = vm.IsBlockerEnabled ? Color.FromArgb("#6EE7B7") : UiTheme.DebtText;
        _openAccessibility.IsVisible = !vm.IsBlockerEnabled;

        if (_apiUrl.Text != vm.ApiBaseUrl)
        {
            _apiUrl.Text = vm.ApiBaseUrl;
        }

        if (_email.Text != vm.Email)
        {
            _email.Text = vm.Email;
        }

        _health.Text = vm.HealthStatus;
        _health.IsVisible = !string.IsNullOrEmpty(vm.HealthStatus);
        _signedOut.IsVisible = !vm.IsLoggedIn;
        _signedIn.IsVisible = vm.IsLoggedIn;
        _accountSettings.IsVisible = vm.IsLoggedIn;
        _account.Text = $"{vm.UserEmail}\n{vm.UserId}";
        _error.Text = vm.ErrorMessage;
        _error.IsVisible = !string.IsNullOrEmpty(vm.ErrorMessage);
        _status.Text = vm.StatusMessage;
        _status.IsVisible = !string.IsNullOrEmpty(vm.StatusMessage);

        _dailyReset.BackgroundColor = vm.RolloverMode == RolloverMode.DailyReset ? UiTheme.Accent : UiTheme.Border;
        _weekendBank.BackgroundColor = vm.RolloverMode == RolloverMode.WeekendHalfBank ? UiTheme.Accent : UiTheme.Border;
        _rolloverDescription.Text = vm.RolloverMode == RolloverMode.DailyReset
            ? "O północy niewykorzystane punkty przepadają. Dług i kary przechodzą na kolejny dzień."
            : "Od poniedziałku do piątku połowa niewykorzystanych punktów trafia do banku weekendowego.";
        _allowDebt.IsToggled = vm.AllowNegativeBalance;
        _timeZone.Text = $"Strefa czasowa: {vm.TimeZoneId}";
    }
}
