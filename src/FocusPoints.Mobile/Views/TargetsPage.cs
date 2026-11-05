using FocusPoints.Mobile.Core.ViewModels;
using FocusPoints.Mobile.Views.Components;
using FocusPoints.Shared.Models;

namespace FocusPoints.Mobile.Views;

public sealed class TargetsPage : ContentPage
{
    private readonly TargetsViewModel _viewModel;
    private readonly StatusBanners _banners;
    private readonly VerticalStackLayout _presets = UiTheme.Stack(6);
    private readonly Entry _search = UiTheme.Entry("Szukaj aplikacji");
    private readonly Picker _apps = new() { Title = "Zainstalowana aplikacja", TextColor = UiTheme.Text, TitleColor = UiTheme.MutedText };
    private readonly Entry _domains = UiTheme.Entry("Domeny WWW, po przecinku (opcjonalnie)", Keyboard.Url);
    private readonly Label _message = UiTheme.Body(null, Color.FromArgb("#6EE7B7"));
    private readonly Label _error = UiTheme.Body(null, UiTheme.DebtText);
    private readonly VerticalStackLayout _targets = UiTheme.Stack();
    private readonly Switch _blockAll = new();
    private readonly Label _blockAllHint = UiTheme.Muted("Odznacz aplikacje, które mają działać bez punktów. Telefon, SMS, ustawienia i FocusPoints działają zawsze.");
    private readonly VerticalStackLayout _appRows = UiTheme.Stack(0);

    public TargetsPage(TargetsViewModel viewModel, StatusBanners banners)
    {
        _viewModel = viewModel;
        _banners = banners;

        _search.TextChanged += (_, e) => viewModel.SearchText = e.NewTextValue ?? string.Empty;
        _domains.TextChanged += (_, e) => viewModel.Domains = e.NewTextValue ?? string.Empty;
        _apps.SelectedIndexChanged += (_, _) =>
            viewModel.SelectedApp = _apps.SelectedIndex >= 0 && _apps.SelectedIndex < viewModel.FilteredApps.Count
                ? viewModel.FilteredApps[_apps.SelectedIndex]
                : null;

        _blockAll.Toggled += (_, e) => _ = viewModel.SetBlockAllAppsAsync(e.Value);
        var blockAllRow = new HorizontalStackLayout { Spacing = 8 };
        blockAllRow.Add(_blockAll);
        blockAllRow.Add(new Label { Text = "Blokuj wszystkie aplikacje poza wybranymi", TextColor = UiTheme.Text, VerticalOptions = LayoutOptions.Center });

        var blockAll = UiTheme.Stack();
        blockAll.Add(UiTheme.Heading("Tryb całego telefonu"));
        blockAll.Add(blockAllRow);
        blockAll.Add(_blockAllHint);
        blockAll.Add(_appRows);

        var add = UiTheme.PrimaryButton("Dodaj blokadę aplikacji");
        add.Command = viewModel.AddSelectedAppCommand;

        var form = UiTheme.Stack();
        form.Add(UiTheme.Heading("Wybierz aplikację z telefonu"));
        form.Add(_apps);
        form.Add(_domains);
        form.Add(add);

        var stack = UiTheme.Stack(12);
        stack.Padding = 16;
        stack.Add(banners);
        stack.Add(UiTheme.Title("Blokady"));
        stack.Add(_error);
        stack.Add(_search);
        stack.Add(UiTheme.Card(blockAll));
        stack.Add(UiTheme.Heading("Szybkie presety"));
        stack.Add(_presets);
        stack.Add(UiTheme.Card(form));
        stack.Add(_message);
        stack.Add(UiTheme.Heading("Twoje blokady"));
        stack.Add(_targets);
        UiTheme.Style(this, new ScrollView { Content = stack }, "Blokady");

        viewModel.PropertyChanged += (_, e) => Dispatcher.Dispatch(() => Render(e.PropertyName));
        Render(null);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _banners.Refresh();
        _viewModel.LoadInstalledApps();
    }

    private void Render(string? property)
    {
        var vm = _viewModel;

        if (property is null or nameof(vm.FilteredApps))
        {
            _apps.ItemsSource = vm.FilteredApps.Select(app => app.Label).ToList();
        }

        if (_blockAll.IsToggled != vm.BlockAllApps)
        {
            _blockAll.IsToggled = vm.BlockAllApps;
        }

        _blockAllHint.IsVisible = vm.BlockAllApps;
        if (property is null or nameof(vm.FilteredApps) or nameof(vm.BlockAllApps) or nameof(vm.AllowedVersion))
        {
            RenderAppRows();
        }

        if (property == nameof(vm.SelectedApp) && vm.SelectedApp is null)
        {
            _apps.SelectedIndex = -1;
        }

        if (property == nameof(vm.Domains) && _domains.Text != vm.Domains)
        {
            _domains.Text = vm.Domains;
        }

        _message.Text = vm.StatusMessage;
        _message.IsVisible = !string.IsNullOrEmpty(vm.StatusMessage);
        _error.Text = vm.ErrorMessage;
        _error.IsVisible = !string.IsNullOrEmpty(vm.ErrorMessage);

        if (property is null or nameof(vm.AvailablePresets))
        {
            _presets.Clear();
            foreach (var preset in vm.AvailablePresets)
            {
                var button = UiTheme.SecondaryButton($"+ {preset.Name}");
                button.Clicked += (_, _) => _ = vm.AddPresetAsync(preset);
                _presets.Add(button);
            }
        }

        if (property is null or nameof(vm.Targets))
        {
            _targets.Clear();
            if (vm.Targets.Count == 0)
            {
                _targets.Add(UiTheme.Muted("Nie masz jeszcze żadnych blokad."));
            }

            foreach (var target in vm.Targets)
            {
                _targets.Add(CreateCard(target));
            }
        }
    }

    private void RenderAppRows()
    {
        _appRows.Clear();
        if (!_viewModel.BlockAllApps)
        {
            return;
        }

        foreach (var app in _viewModel.FilteredApps)
        {
            var blocked = new CheckBox { IsChecked = _viewModel.IsAppBlocked(app.PackageName) };
            blocked.CheckedChanged += (_, e) => _ = _viewModel.SetAppBlockedAsync(app.PackageName, e.Value);

            var row = new HorizontalStackLayout { Spacing = 4 };
            row.Add(blocked);
            row.Add(new Label { Text = app.Label, TextColor = UiTheme.Text, VerticalOptions = LayoutOptions.Center });
            _appRows.Add(row);
        }
    }

    private Border CreateCard(BlockedTarget target)
    {
        var enabled = new Switch { IsToggled = target.IsEnabled };
        enabled.Toggled += (_, e) => _ = _viewModel.SetEnabledAsync(target, e.Value);

        var header = new HorizontalStackLayout { Spacing = 8 };
        header.Add(enabled);
        header.Add(new Label { Text = target.Name, FontAttributes = FontAttributes.Bold, TextColor = UiTheme.Text, VerticalOptions = LayoutOptions.Center });

        var column = UiTheme.Stack(4);
        column.Add(header);
        if (!string.IsNullOrEmpty(target.AndroidPackageName))
        {
            column.Add(UiTheme.Muted($"📱 {target.AndroidPackageName}"));
        }

        if (target.Domains.Count > 0)
        {
            column.Add(UiTheme.Muted($"🌐 {string.Join(", ", target.Domains)}"));
        }

        var delete = UiTheme.SecondaryButton("Usuń");
        delete.Clicked += (_, _) => _ = _viewModel.DeleteAsync(target);
        column.Add(delete);
        return UiTheme.Card(column);
    }
}
