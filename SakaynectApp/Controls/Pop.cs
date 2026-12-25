using Microsoft.Maui.Controls.Shapes;

namespace SakaynectApp.Controls;

/// <summary>Komyut's own dialogs and toasts, drawn over whatever page is showing.</summary>
public static class Pop
{
    private static Action<bool>? _close;

    private static Grid? Root
    {
        get
        {
            var page = Application.Current?.Windows.FirstOrDefault()?.Page;
            return ((page?.Navigation.ModalStack.LastOrDefault() ?? page) as ContentPage)?.Content as Grid;
        }
    }

    private static object Res(string key) => Application.Current!.Resources[key];

    private static void Cover(Grid root, View v)
    {
        Grid.SetRowSpan(v, Math.Max(1, root.RowDefinitions.Count));
        Grid.SetColumnSpan(v, Math.Max(1, root.ColumnDefinitions.Count));
        v.ZIndex = 100;
        root.Add(v);
    }

    /// <summary>For the Back button: closes an open dialog as "no".</summary>
    public static bool TryClose()
    {
        if (_close == null) return false;
        _close(false);
        return true;
    }

    /// <summary>Asks something, or just tells it when there is no <paramref name="cancel"/>. True means the main button.</summary>
    public static async Task<bool> AskAsync(string scene, string title, string text, string ok, string? cancel = null, bool danger = false)
    {
        if (Root is not { } root) return false;
        TryClose();
        var answer = new TaskCompletionSource<bool>();
        void Close(bool yes) => answer.TrySetResult(yes);
        _close = Close;

        var yes = new Button { Text = ok, Style = (Style)Res("Primary") };
        if (danger) yes.BackgroundColor = (Color)Res("Danger");
        yes.Clicked += (_, _) => Close(true);
        var art = new Image { Source = $"scene_{scene}.png", HeightRequest = 168, Aspect = Aspect.AspectFit, Margin = new Thickness(0, -6, 0, 4) };
        var stack = new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                art,
                new Label { Text = title, FontFamily = "Display", FontSize = 23, HorizontalTextAlignment = TextAlignment.Center },
                new Label { Text = text, Style = (Style)Res("Small"), FontSize = 15, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(4, 0, 4, 8) },
                yes
            }
        };
        if (cancel != null)
        {
            var no = new Button { Text = cancel, Style = (Style)Res("Quiet") };
            no.Clicked += (_, _) => Close(false);
            stack.Add(no);
        }
        var card = new Border { Content = stack, BackgroundColor = Colors.White, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 28 }, Padding = new Thickness(22, 18, 22, 16), WidthRequest = Math.Min(360, root.Width - 40), HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        var scrim = new BoxView { Color = Color.FromArgb("#0E1533"), Opacity = 0 };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => Close(false);
        scrim.GestureRecognizers.Add(tap);
        var layer = new Grid { Children = { scrim, card } };
        Cover(root, layer);
        SemanticScreenReader.Announce($"{title}. {text}");

        if (Motion.On)
        {
            (card.TranslationY, card.Scale, card.Opacity, art.Scale) = (70, .92, 0, .5);
            _ = scrim.FadeToAsync(.55, 200);
            _ = card.FadeToAsync(1, 140);
            _ = card.ScaleToAsync(1, 300, Easing.CubicOut);
            _ = card.TranslateToAsync(0, 0, 300, Easing.CubicOut);
            _ = art.ScaleToAsync(1, 620, Easing.SpringOut);
        }
        else scrim.Opacity = .55;

        var result = await answer.Task;
        if (_close == Close) _close = null;
        if (Motion.On) await Task.WhenAll(scrim.FadeToAsync(0, 150), card.FadeToAsync(0, 130), card.TranslateToAsync(0, 36, 150, Easing.CubicIn));
        root.Remove(layer);
        return result;
    }

    private static View? _toast;

    /// <summary>A short confirmation that drops in from the top and leaves on its own.</summary>
    public static async void Toast(string text)
    {
        if (Root is not { } root) return;
        (_toast?.Parent as Grid)?.Remove(_toast);
        var face = new Image { Source = "komyut_mark.png", WidthRequest = 30, HeightRequest = 30 };
        var row = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 10 };
        row.Add(face);
        row.Add(new Label { Text = text, TextColor = Colors.White, FontFamily = "SemiBold", FontSize = 15, VerticalOptions = LayoutOptions.Center }, 1);
        var toast = new Border
        {
            Content = row, BackgroundColor = Color.FromArgb("#0E1533"), StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 22 },
            Padding = new Thickness(8, 7, 18, 7), Margin = new Thickness(16, 74, 16, 0), VerticalOptions = LayoutOptions.Start, HorizontalOptions = LayoutOptions.Center, InputTransparent = true
        };
        _toast = toast;
        Cover(root, toast);
        SemanticScreenReader.Announce(text);
        if (Motion.On)
        {
            (toast.TranslationY, toast.Opacity) = (-90, 0);
            _ = toast.FadeToAsync(1, 120);
            _ = toast.TranslateToAsync(0, 0, 420, Easing.SpringOut);
            face.Rotation = -30;
            _ = face.RotateToAsync(0, 700, Easing.SpringOut);
        }
        await Task.Delay(2600);
        if (_toast != toast) return;
        await Task.WhenAll(toast.FadeToAsync(0, 180), toast.TranslateToAsync(0, -60, 200, Easing.CubicIn));
        (toast.Parent as Grid)?.Remove(toast);
        if (_toast == toast) _toast = null;
    }
}
