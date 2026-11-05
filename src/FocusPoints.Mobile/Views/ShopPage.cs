using System.Globalization;
using FocusPoints.Mobile.Core.ViewModels;
using FocusPoints.Mobile.Views.Components;
using FocusPoints.Shared;

namespace FocusPoints.Mobile.Views;

public sealed class ShopPage : ContentPage
{
    private readonly ShopViewModel _viewModel;
    private readonly StatusBanners _banners;
    private readonly Label _points = UiTheme.Heading(string.Empty);
    private readonly Picker _target = new() { Title = "Cel odblokowania", TextColor = UiTheme.Text, TitleColor = UiTheme.MutedText };
    private readonly VerticalStackLayout _packages = UiTheme.Stack();
    private readonly Entry _custom = UiTheme.Entry("Liczba minut", Keyboard.Numeric);
    private readonly Label _customInfo = UiTheme.Muted();
    private readonly Button _buyCustom = UiTheme.PrimaryButton("Kup własną liczbę minut");
    private readonly Label _message = UiTheme.Body(null, Color.FromArgb("#6EE7B7"));
    private readonly Label _error = UiTheme.Body(null, UiTheme.DebtText);
    private readonly VerticalStackLayout _unlocks = UiTheme.Stack(6);
    private readonly IDispatcherTimer _timer;
    private readonly Dictionary<string, Label> _unlockLabels = [];
    private IReadOnlyList<PurchaseOption> _renderedOptions = [];

    public ShopPage(ShopViewModel viewModel, StatusBanners banners)
    {
        _viewModel = viewModel;
        _banners = banners;

        _target.SelectedIndexChanged += (_, _) =>
        {
            if (_target.SelectedIndex >= 0 && _target.SelectedIndex < _renderedOptions.Count)
            {
                viewModel.SelectedTargetId = _renderedOptions[_target.SelectedIndex].Id;
            }
        };

        _custom.Text = "10";
        _custom.TextChanged += (_, e) =>
            viewModel.CustomMinutes = int.TryParse(e.NewTextValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes) ? minutes : null;
        _buyCustom.Clicked += (_, _) => _ = viewModel.BuyAsync(viewModel.CustomMinutes!.Value);

        var stack = UiTheme.Stack(12);
        stack.Padding = 16;
        stack.Add(banners);
        stack.Add(UiTheme.Title("Sklep z Czasem"));
        stack.Add(_points);
        stack.Add(UiTheme.Muted("2 punkty = 1 minuta dostępu"));
        stack.Add(_target);
        stack.Add(_packages);
        stack.Add(_custom);
        stack.Add(_customInfo);
        stack.Add(_buyCustom);
        stack.Add(_message);
        stack.Add(_error);
        stack.Add(UiTheme.Heading("Aktywne odblokowania"));
        stack.Add(_unlocks);
        UiTheme.Style(this, new ScrollView { Content = stack }, "Sklep");

        _timer = Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) => viewModel.Tick();

        viewModel.PropertyChanged += (_, e) => Dispatcher.Dispatch(() =>
        {
            if (e.PropertyName == nameof(ShopViewModel.ActiveUnlocks))
            {
                RenderUnlocks();
            }
            else
            {
                Render();
            }
        });
        Render();
        RenderUnlocks();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _banners.Refresh();
        _timer.Start();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _timer.Stop();
    }

    private void Render()
    {
        var vm = _viewModel;
        _points.Text = $"Saldo: {vm.CurrentPoints} pkt";

        if (!ReferenceEquals(_renderedOptions, vm.Options))
        {
            _renderedOptions = vm.Options;
            _target.ItemsSource = _renderedOptions.Select(option => option.Label).ToList();
        }

        var selected = _renderedOptions.ToList().FindIndex(option => option.Id == vm.SelectedTargetId);
        if (_target.SelectedIndex != selected)
        {
            _target.SelectedIndex = selected;
        }

        _packages.Clear();
        foreach (var minutes in FocusConstants.ShopPackagesMinutes)
        {
            var button = UiTheme.PrimaryButton(ShopViewModel.CostLabel(minutes));
            button.IsEnabled = !vm.IsBusy && vm.PurchaseBlocker(minutes) is null;
            button.Clicked += (_, _) => _ = vm.BuyAsync(minutes);
            _packages.Add(button);
        }

        var blocker = vm.PurchaseBlocker(vm.CustomMinutes);
        _customInfo.Text = blocker ?? $"Koszt: {vm.CustomMinutes * FocusConstants.PointsPerMinute} pkt";
        _buyCustom.IsEnabled = !vm.IsBusy && blocker is null;
        _message.Text = vm.StatusMessage;
        _message.IsVisible = !string.IsNullOrEmpty(vm.StatusMessage);
        _error.Text = vm.ErrorMessage;
        _error.IsVisible = !string.IsNullOrEmpty(vm.ErrorMessage);
    }

    /// <summary>Odliczanie zmienia tylko tekst: przyciski muszą zostać pod palcem użytkownika.</summary>
    private void RenderUnlocks()
    {
        var rows = _viewModel.ActiveUnlocks;
        if (rows.Select(row => row.Id).SequenceEqual(_unlockLabels.Keys))
        {
            foreach (var row in rows)
            {
                _unlockLabels[row.Id].Text = $"{row.Label}: {row.Remaining}";
            }

            if (rows.Count > 0)
            {
                return;
            }
        }

        _unlocks.Clear();
        _unlockLabels.Clear();
        if (rows.Count == 0)
        {
            _unlocks.Add(UiTheme.Muted("Brak aktywnych odblokowań."));
        }

        foreach (var unlock in rows)
        {
            var label = UiTheme.Body($"{unlock.Label}: {unlock.Remaining}");
            _unlockLabels[unlock.Id] = label;

            var column = UiTheme.Stack(4);
            column.Add(label);
            if (unlock.AndroidPackageName is { } package)
            {
                var launch = UiTheme.SecondaryButton("Uruchom aplikację");
                launch.Clicked += (_, _) => _viewModel.LaunchApp(package);
                column.Add(launch);
            }

            _unlocks.Add(UiTheme.Card(column));
        }
    }
}
