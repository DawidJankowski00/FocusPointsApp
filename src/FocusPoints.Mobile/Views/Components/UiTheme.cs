using Microsoft.Maui.Controls.Shapes;

namespace FocusPoints.Mobile.Views.Components;

/// <summary>Paleta identyczna z rozszerzeniem Chrome oraz fabryki powtarzalnych kontrolek.</summary>
public static class UiTheme
{
    public static readonly Color Background = Color.FromArgb("#0F172A");
    public static readonly Color CardBackground = Color.FromArgb("#1E293B");
    public static readonly Color Border = Color.FromArgb("#334155");
    public static readonly Color Accent = Color.FromArgb("#4F46E5");
    public static readonly Color AccentText = Color.FromArgb("#A5B4FC");
    public static readonly Color Success = Color.FromArgb("#059669");
    public static readonly Color Debt = Color.FromArgb("#E11D48");
    public static readonly Color DebtText = Color.FromArgb("#FDA4AF");
    public static readonly Color Warning = Color.FromArgb("#B45309");
    public static readonly Color Text = Color.FromArgb("#F1F5F9");
    public static readonly Color MutedText = Color.FromArgb("#94A3B8");

    public static Label Title(string text) => new()
    {
        Text = text,
        FontSize = 22,
        FontAttributes = FontAttributes.Bold,
        TextColor = Text,
    };

    public static Label Heading(string text) => new()
    {
        Text = text,
        FontSize = 16,
        FontAttributes = FontAttributes.Bold,
        TextColor = Text,
    };

    public static Label Body(string? text = null, Color? color = null) => new()
    {
        Text = text,
        FontSize = 14,
        TextColor = color ?? Text,
    };

    public static Label Muted(string? text = null) => Body(text, MutedText);

    public static Border Card(View content) => new()
    {
        BackgroundColor = CardBackground,
        Stroke = Border,
        StrokeThickness = 1,
        StrokeShape = new RoundRectangle { CornerRadius = 10 },
        Padding = 12,
        Content = content,
    };

    public static Border Banner(string text, Color background, Action? onTap = null)
    {
        var banner = new Border
        {
            BackgroundColor = background,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 8 },
            Padding = new Thickness(12, 8),
            Content = Body(text, Colors.White),
        };

        if (onTap is not null)
        {
            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) => onTap();
            banner.GestureRecognizers.Add(tap);
        }

        return banner;
    }

    public static Button PrimaryButton(string text) => StyledButton(text, Accent);

    public static Button SuccessButton(string text) => StyledButton(text, Success);

    public static Button SecondaryButton(string text) => StyledButton(text, Border);

    public static Button DangerButton(string text) => StyledButton(text, Debt);

    public static Entry Entry(string? placeholder = null, Keyboard? keyboard = null) => new()
    {
        Placeholder = placeholder,
        Keyboard = keyboard ?? Keyboard.Default,
        TextColor = Text,
        PlaceholderColor = MutedText,
        BackgroundColor = Background,
    };

    public static VerticalStackLayout Stack(double spacing = 10) => new() { Spacing = spacing };

    public static ContentPage Style(ContentPage page, View content, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(page);

        page.Title = title;
        page.BackgroundColor = Background;
        page.Content = content;
        return page;
    }

    private static Button StyledButton(string text, Color color) => new()
    {
        Text = text,
        BackgroundColor = color,
        TextColor = Colors.White,
        CornerRadius = 8,
    };
}
