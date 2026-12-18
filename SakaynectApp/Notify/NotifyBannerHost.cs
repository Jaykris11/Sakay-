namespace SakaynectApp.Notify;

/// <summary>
/// Overlay that shows notification banners at the top of the map.
/// Pure C# (no XAML). Empty areas let touches pass through to the map; banners themselves are tappable.
/// Styles: Ambient = small dark pill, Standard = white card with colored edge, Urgent = solid color, bigger text.
/// </summary>
public sealed class NotifyBannerHost : ContentView
{
    private sealed class Live
    {
        public Border View = null!;
        public Label Title = null!;
        public Label Body = null!;
        public BannerModel Model = null!;
        public CancellationTokenSource Cts = new();
        public long Order;
    }

    private readonly VerticalStackLayout _stack = new() { Spacing = 8, Padding = new Thickness(12, 0) };
    private readonly Dictionary<string, Live> _live = new();
    private long _order;
    private const int MaxVisible = 3;

    public NotifyBannerHost()
    {
        InputTransparent = true;
        CascadeInputTransparent = false;
        VerticalOptions = LayoutOptions.Start;
        Margin = new Thickness(0, 96, 0, 0);   // sits just under the top filter chips
        Content = _stack;
    }

    public int VisibleCount => _live.Count;

    public void Show(BannerModel m)
    {
        // same key already on screen -> update it in place (countdowns, per-head price, "8/10 settled"...)
        if (_live.TryGetValue(m.Key, out var existing))
        {
            existing.Model = m;
            existing.Title.Text = m.Title;
            existing.Body.Text = m.Body;
            RestartTimer(existing);
            _ = existing.View.ScaleToAsync(1.04, 90).ContinueWith(_ => MainThread.BeginInvokeOnMainThread(() => _ = existing.View.ScaleToAsync(1.0, 120)));
            return;
        }

        // make room: evict the oldest lowest-priority banner
        while (_live.Count >= MaxVisible)
        {
            var victim = _live.Values.OrderBy(l => l.Model.Priority).ThenBy(l => l.Order).First();
            Dismiss(victim, animate: false);
        }

        var live = Build(m);
        _live[m.Key] = live;
        _stack.Insert(0, live.View);
        _ = AnimateIn(live);
        RestartTimer(live);
    }

    private Live Build(BannerModel m)
    {
        var accent = Color.FromArgb(m.Accent);
        bool urgent = m.Priority == NotifyPriority.Urgent;
        bool ambient = m.Priority == NotifyPriority.Ambient;
        bool driver = m.Role == NotifyRole.Driver;

        var textColor = urgent ? Colors.White : Color.FromArgb("#0F2954");
        var subColor = urgent ? Color.FromArgb("#E2E8F0") : Color.FromArgb("#475569");
        if (ambient) { textColor = Colors.White; subColor = Color.FromArgb("#CBD5E1"); }

        var title = new Label
        {
            Text = m.Title,
            FontAttributes = FontAttributes.Bold,
            FontSize = urgent ? (driver ? 18 : 16) : (ambient ? 12 : 14),
            TextColor = textColor,
            LineBreakMode = LineBreakMode.TailTruncation
        };
        var body = new Label
        {
            Text = m.Body,
            FontSize = urgent ? (driver ? 14 : 13) : (ambient ? 11 : 12),
            TextColor = subColor,
            IsVisible = !string.IsNullOrWhiteSpace(m.Body)
        };
        var text = new VerticalStackLayout { Spacing = 1, VerticalOptions = LayoutOptions.Center, Children = { title, body } };

        double iconSize = ambient ? 30 : (urgent && driver ? 52 : 44);
        var icon = new Border
        {
            WidthRequest = iconSize,
            HeightRequest = iconSize,
            StrokeThickness = 0,
            BackgroundColor = urgent ? Color.FromArgb("#33FFFFFF") : accent.WithAlpha(0.16f),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(iconSize / 2) },
            VerticalOptions = LayoutOptions.Center,
            Content = new Label
            {
                Text = m.Icon,
                FontSize = iconSize * 0.5,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center
            }
        };

        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 10,
            Padding = ambient ? new Thickness(10, 6) : new Thickness(12, urgent && driver ? 14 : 10)
        };
        grid.Add(icon, 0, 0);
        grid.Add(text, 1, 0);

        var live = new Live { Model = m, Title = title, Body = body, Order = ++_order };

        if (!string.IsNullOrEmpty(m.ActionLabel) && m.Action != null)
        {
            var btn = new Border
            {
                BackgroundColor = urgent ? Colors.White : accent,
                StrokeThickness = 0,
                Padding = new Thickness(12, 7),
                VerticalOptions = LayoutOptions.Center,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(14) },
                Content = new Label
                {
                    Text = m.ActionLabel,
                    FontSize = 12,
                    FontAttributes = FontAttributes.Bold,
                    TextColor = urgent ? accent : Colors.White
                }
            };
            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) =>
            {
                try { await m.Action!(); } catch { }
                Dismiss(live, animate: true);
            };
            btn.GestureRecognizers.Add(tap);
            grid.Add(btn, 2, 0);
        }

        var border = new Border
        {
            Content = grid,
            StrokeThickness = urgent ? 0 : (ambient ? 0 : 1.6),
            Stroke = accent,
            BackgroundColor = urgent ? accent : (ambient ? Color.FromArgb("#E60F2954") : Colors.White),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(ambient ? 22 : 20) },
            Shadow = new Shadow { Brush = Brush.Black, Offset = new Point(0, 6), Radius = 14, Opacity = 0.28f },
            HorizontalOptions = ambient ? LayoutOptions.Start : LayoutOptions.Fill,
            Opacity = 0,
            TranslationY = -50
        };
        var dismissTap = new TapGestureRecognizer();
        dismissTap.Tapped += (_, _) => Dismiss(live, animate: true);
        border.GestureRecognizers.Add(dismissTap);

        live.View = border;
        return live;
    }

    private static async Task AnimateIn(Live l)
    {
        try
        {
            await Task.WhenAll(l.View.FadeToAsync(1, 200, Easing.CubicOut), l.View.TranslateToAsync(0, 0, 300, Easing.SpringOut));
            if (l.Model.Priority == NotifyPriority.Urgent)   // a short attention "bump"
            {
                await l.View.ScaleToAsync(1.03, 100);
                await l.View.ScaleToAsync(1.0, 120);
            }
        }
        catch { }
    }

    private void RestartTimer(Live l)
    {
        try { l.Cts.Cancel(); } catch { }
        l.Cts = new CancellationTokenSource();
        var cts = l.Cts;
        _ = Task.Run(async () =>
        {
            try
            {
                long end = Environment.TickCount64 + l.Model.DurationMs;
                while (!cts.IsCancellationRequested)
                {
                    await Task.Delay(1000, cts.Token);
                    if (l.Model.LiveBody != null)
                    {
                        var txt = l.Model.LiveBody();
                        if (txt == null) { MainThread.BeginInvokeOnMainThread(() => Dismiss(l, true)); return; }
                        MainThread.BeginInvokeOnMainThread(() => { l.Body.Text = txt; l.Body.IsVisible = true; });
                    }
                    if (!l.Model.Sticky && Environment.TickCount64 >= end)
                    {
                        MainThread.BeginInvokeOnMainThread(() => Dismiss(l, true));
                        return;
                    }
                }
            }
            catch { }
        });
    }

    private void Dismiss(Live l, bool animate)
    {
        if (!_live.Remove(l.Model.Key)) return;
        try { l.Cts.Cancel(); } catch { }
        if (!animate) { _stack.Remove(l.View); return; }
        _ = Task.Run(async () =>
        {
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                try
                {
                    await Task.WhenAll(l.View.FadeToAsync(0, 180), l.View.TranslateToAsync(0, -30, 180, Easing.CubicIn));
                }
                catch { }
                _stack.Remove(l.View);
            });
        });
    }
}
