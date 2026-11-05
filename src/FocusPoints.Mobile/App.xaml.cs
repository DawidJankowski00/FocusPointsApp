namespace FocusPoints.Mobile;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(new ContentPage
        {
            BackgroundColor = Color.FromArgb("#0F172A"),
            Content = new Label
            {
                Text = "FocusPoints",
                TextColor = Colors.White,
                FontSize = 24,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
            },
        });
}
