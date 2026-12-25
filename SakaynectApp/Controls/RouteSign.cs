using Microsoft.Maui.Controls.Shapes;

namespace SakaynectApp.Controls;

/// <summary>A route written like the painted signboard (karatula) in a jeepney's windshield.</summary>
public class RouteSign : Border
{
    public static readonly BindableProperty RouteProperty = BindableProperty.Create(nameof(Route), typeof(string), typeof(RouteSign), "",
        propertyChanged: (b, _, v) => ((RouteSign)b)._text.Text = Display((string?)v));
    public static readonly BindableProperty SizeProperty = BindableProperty.Create(nameof(Size), typeof(double), typeof(RouteSign), 16.0,
        propertyChanged: (b, _, v) => ((RouteSign)b)._text.FontSize = (double)v);

    private readonly Label _text = new() { FontFamily = "Sign", FontSize = 16, TextColor = Color.FromArgb("#0E1533"), LineBreakMode = LineBreakMode.TailTruncation, VerticalTextAlignment = TextAlignment.Center };

    public string Route { get => (string)GetValue(RouteProperty); set => SetValue(RouteProperty, value); }
    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }

    public RouteSign()
    {
        BackgroundColor = Color.FromArgb("#FFC61A");
        StrokeThickness = 0;
        StrokeShape = new RoundRectangle { CornerRadius = 3 };
        Padding = new Thickness(8, 2, 8, 3);
        HorizontalOptions = LayoutOptions.Start;
        Content = _text;
    }

    public static string Display(string? route) => (route ?? "").Replace(" → ", " – ");
}
