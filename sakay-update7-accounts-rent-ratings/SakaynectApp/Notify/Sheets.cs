using Microsoft.Maui.Controls.Shapes;

namespace SakaynectApp.Notify;

/// <summary>Shared look for the app's pop-up sheets (dark scrim + rounded white panel that slides in).</summary>
public abstract class SheetBase : Grid
{
    protected readonly BoxView Scrim = new() { Color = Color.FromArgb("#990F172A") };
    protected readonly Border Panel;
    protected readonly VerticalStackLayout Body = new() { Spacing = 10 };

    protected SheetBase(bool bottom)
    {
        IsVisible = false;
        Panel = new Border
        {
            VerticalOptions = bottom ? LayoutOptions.End : LayoutOptions.Center,
            Margin = bottom ? new Thickness(0) : new Thickness(18, 0),
            BackgroundColor = Colors.White,
            StrokeThickness = 0,
            Padding = new Thickness(18, 12, 18, bottom ? 26 : 18),
            StrokeShape = new RoundRectangle { CornerRadius = bottom ? new CornerRadius(26, 26, 0, 0) : new CornerRadius(26) },
            Shadow = new Shadow { Brush = Brush.Black, Offset = new Point(0, -4), Radius = 20, Opacity = 0.25f },
            Content = Body
        };
        // swallow taps on the panel so they never reach the scrim
        Panel.GestureRecognizers.Add(new TapGestureRecognizer());

        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => OnScrimTapped();
        Scrim.GestureRecognizers.Add(tap);

        Children.Add(Scrim);
        Children.Add(Panel);
    }

    protected virtual void OnScrimTapped() { }

    protected async Task OpenAsync()
    {
        IsVisible = true;
        Scrim.Opacity = 0;
        Panel.TranslationY = 520;
        await Task.WhenAll(Scrim.FadeToAsync(1, 180), Panel.TranslateToAsync(0, 0, 320, Easing.CubicOut));
    }

    protected async Task CloseAsync()
    {
        try
        {
            await Task.WhenAll(Scrim.FadeToAsync(0, 150), Panel.TranslateToAsync(0, 520, 220, Easing.CubicIn));
        }
        catch { }
        IsVisible = false;
    }

    protected static View HandleBar() => new Border
    {
        WidthRequest = 44, HeightRequest = 5, BackgroundColor = Color.FromArgb("#CBD5E1"), StrokeThickness = 0,
        HorizontalOptions = LayoutOptions.Center,
        StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(3) }
    };

    protected static Label Title(string text) => new()
    {
        Text = text, FontSize = 18, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#0F2954"),
        HorizontalTextAlignment = TextAlignment.Center
    };

    protected static Label Sub(string text) => new()
    {
        Text = text, FontSize = 12, TextColor = Color.FromArgb("#64748B"), HorizontalTextAlignment = TextAlignment.Center,
        IsVisible = !string.IsNullOrWhiteSpace(text)
    };

    protected static Border Pill(string text, string bg, string fg, Action onTap, double hPad = 20)
    {
        var b = new Border
        {
            BackgroundColor = Color.FromArgb(bg), StrokeThickness = 0, Padding = new Thickness(hPad, 11),
            HorizontalOptions = LayoutOptions.Fill,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(16) },
            Content = new Label { Text = text, FontSize = 14, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb(fg), HorizontalTextAlignment = TextAlignment.Center }
        };
        var t = new TapGestureRecognizer();
        t.Tapped += (_, _) => onTap();
        b.GestureRecognizers.Add(t);
        return b;
    }
}

// =====================================================================================
//  PickerSheet - a designed replacement for DisplayActionSheet (Kumpare presets, which ride to wave at...)
// =====================================================================================
public sealed record PickItem(string Id, string Icon, string Title, string Subtitle, string Accent = "#2563EB", string? Right = null);
public sealed record PickResult(string Id, string? Chip);

public sealed class PickerSheet : SheetBase
{
    private TaskCompletionSource<PickResult?>? _tcs;
    private string? _chip;

    public PickerSheet() : base(bottom: true) { }

    protected override void OnScrimTapped() => _tcs?.TrySetResult(null);

    public async Task<PickResult?> PickAsync(string title, string subtitle, IList<PickItem> items,
        IList<string>? chips = null, string? chipsLabel = null)
    {
        if (_tcs != null) return null;
        _tcs = new TaskCompletionSource<PickResult?>();
        Body.Children.Clear();
        Body.Add(HandleBar());
        Body.Add(Title(title));
        Body.Add(Sub(subtitle));

        if (chips is { Count: > 0 })
        {
            _chip = chips[0];
            if (!string.IsNullOrEmpty(chipsLabel))
                Body.Add(new Label { Text = chipsLabel, FontSize = 11, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#64748B") });
            var row = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, JustifyContent = Microsoft.Maui.Layouts.FlexJustify.Start };
            var chipViews = new List<(Border b, Label l, string name)>();
            void Restyle()
            {
                foreach (var (b, l, name) in chipViews)
                {
                    bool on = name == _chip;
                    b.BackgroundColor = Color.FromArgb(on ? "#0F2954" : "#F1F5F9");
                    l.TextColor = Color.FromArgb(on ? "#FFFFFF" : "#475569");
                }
            }
            foreach (var name in chips)
            {
                var lbl = new Label { Text = name, FontSize = 12, FontAttributes = FontAttributes.Bold };
                var chip = new Border
                {
                    StrokeThickness = 0, Padding = new Thickness(12, 7), Margin = new Thickness(0, 0, 8, 6),
                    StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(14) }, Content = lbl
                };
                string captured = name;
                var t = new TapGestureRecognizer();
                t.Tapped += (_, _) => { _chip = captured; Restyle(); };
                chip.GestureRecognizers.Add(t);
                chipViews.Add((chip, lbl, name));
                row.Add(chip);
            }
            Restyle();
            Body.Add(row);
        }

        var list = new VerticalStackLayout { Spacing = 8 };
        foreach (var it in items)
        {
            var accent = Color.FromArgb(it.Accent);
            var iconCircle = new Border
            {
                WidthRequest = 44, HeightRequest = 44, StrokeThickness = 0, BackgroundColor = accent.WithAlpha(0.14f),
                StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(22) },
                Content = new Label { Text = it.Icon, FontSize = 22, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center }
            };
            var texts = new VerticalStackLayout
            {
                Spacing = 1, VerticalOptions = LayoutOptions.Center,
                Children =
                {
                    new Label { Text = it.Title, FontSize = 14, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#0F2954") },
                    new Label { Text = it.Subtitle, FontSize = 11, TextColor = Color.FromArgb("#64748B"), IsVisible = !string.IsNullOrEmpty(it.Subtitle) }
                }
            };
            var g = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 12 };
            g.Add(iconCircle, 0, 0);
            g.Add(texts, 1, 0);
            if (!string.IsNullOrEmpty(it.Right))
                g.Add(new Label { Text = it.Right, FontSize = 13, FontAttributes = FontAttributes.Bold, TextColor = accent, VerticalOptions = LayoutOptions.Center }, 2, 0);

            var row = new Border
            {
                Content = g, BackgroundColor = Color.FromArgb("#F8FAFC"), Stroke = Color.FromArgb("#E2E8F0"), StrokeThickness = 1,
                Padding = new Thickness(12, 9), StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(18) }
            };
            string id = it.Id;
            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) =>
            {
                try { await row.ScaleToAsync(0.97, 60); await row.ScaleToAsync(1, 60); } catch { }
                _tcs?.TrySetResult(new PickResult(id, _chip));
            };
            row.GestureRecognizers.Add(tap);
            list.Add(row);
        }
        Body.Add(new ScrollView { Content = list, MaximumHeightRequest = 330 });
        Body.Add(Pill("Cancel", "#F1F5F9", "#64748B", () => _tcs?.TrySetResult(null)));

        await OpenAsync();
        var result = await _tcs.Task;
        await CloseAsync();
        _tcs = null;
        return result;
    }
}

// =====================================================================================
//  RateSheet - shown after the commuter gets off a vehicle
// =====================================================================================
public sealed record RateResult(int Stars, List<string> Tags, string Comment);

public sealed class RateSheet : SheetBase
{
    private TaskCompletionSource<RateResult?>? _tcs;
    private int _stars;
    private readonly List<Label> _starLabels = new();
    private readonly Label _caption = new() { FontSize = 13, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center, TextColor = Color.FromArgb("#B45309") };
    private readonly FlexLayout _chipRow = new() { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, JustifyContent = Microsoft.Maui.Layouts.FlexJustify.Center };
    private readonly HashSet<string> _tags = new();
    private readonly Editor _comment = new()
    {
        Placeholder = "Leave a comment for the driver (optional)", MaxLength = 200, HeightRequest = 84, FontSize = 13,
        BackgroundColor = Colors.Transparent, TextColor = Color.FromArgb("#0F2954")
    };
    private Border _submit = null!;
    private bool _positiveBand;

    private static readonly string[] Captions = { "", "Hindi maganda 😞", "Pwede pa 😕", "Okay lang 🙂", "Maganda! 😊", "Ang galing! 🤩" };
    private static readonly string[] Positive = { "Safe driving", "Malinis", "Mabait si kuya", "Mabilis", "Maluwag" };
    private static readonly string[] Negative = { "Mabilis magpatakbo", "Siksikan", "Marumi", "Mabagal", "Maingay" };

    public RateSheet() : base(bottom: false) { }

    protected override void OnScrimTapped() => _tcs?.TrySetResult(null);

    public async Task<RateResult?> ShowAsync(string label, string plate)
    {
        if (_tcs != null) return null;
        _tcs = new TaskCompletionSource<RateResult?>();
        _stars = 0; _tags.Clear(); _starLabels.Clear(); _comment.Text = ""; _caption.Text = "Tap a star";
        Body.Children.Clear();

        Body.Add(new Label { Text = "🛬", FontSize = 34, HorizontalTextAlignment = TextAlignment.Center });
        Body.Add(Title("How was your ride?"));
        Body.Add(Sub($"{label} • {plate}"));

        var stars = new HorizontalStackLayout { HorizontalOptions = LayoutOptions.Center, Spacing = 6 };
        for (int i = 1; i <= 5; i++)
        {
            int n = i;
            var s = new Label { Text = "☆", FontSize = 40, TextColor = Color.FromArgb("#CBD5E1") };
            var t = new TapGestureRecognizer();
            t.Tapped += async (_, _) => await SetStarsAsync(n);
            s.GestureRecognizers.Add(t);
            _starLabels.Add(s);
            stars.Add(s);
        }
        Body.Add(stars);
        Body.Add(_caption);
        Body.Add(_chipRow);

        Body.Add(new Border
        {
            Content = _comment, BackgroundColor = Color.FromArgb("#F8FAFC"), Stroke = Color.FromArgb("#E2E8F0"), StrokeThickness = 1,
            Padding = new Thickness(10, 4), StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(14) }
        });

        var row = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(new GridLength(2, GridUnitType.Star)) }, ColumnSpacing = 10 };
        row.Add(Pill("Skip", "#F1F5F9", "#64748B", () => _tcs?.TrySetResult(null)), 0, 0);
        _submit = Pill("Submit rating", "#2563EB", "#FFFFFF", () =>
        {
            if (_stars < 1) return;
            _tcs?.TrySetResult(new RateResult(_stars, _tags.ToList(), (_comment.Text ?? "").Trim()));
        });
        _submit.Opacity = 0.4;
        row.Add(_submit, 1, 0);
        Body.Add(row);

        BuildChips();
        await OpenAsync();
        var result = await _tcs.Task;
        await CloseAsync();
        _tcs = null;
        return result;
    }

    private async Task SetStarsAsync(int n)
    {
        _stars = n;
        for (int i = 0; i < _starLabels.Count; i++)
        {
            bool on = i < n;
            _starLabels[i].Text = on ? "★" : "☆";
            _starLabels[i].TextColor = Color.FromArgb(on ? "#F59E0B" : "#CBD5E1");
        }
        _caption.Text = Captions[n];
        _submit.Opacity = 1;
        if (_positiveBand != (n >= 4) || _chipRow.Children.Count == 0) { _tags.Clear(); BuildChips(); }
        try { await _starLabels[n - 1].ScaleToAsync(1.3, 80); await _starLabels[n - 1].ScaleToAsync(1, 100); } catch { }
    }

    private void BuildChips()
    {
        _positiveBand = _stars >= 4 || _stars == 0;
        _chipRow.Children.Clear();
        foreach (var name in _positiveBand ? Positive : Negative)
        {
            var lbl = new Label { Text = name, FontSize = 12, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#475569") };
            var chip = new Border
            {
                StrokeThickness = 0, BackgroundColor = Color.FromArgb("#F1F5F9"), Padding = new Thickness(12, 7), Margin = new Thickness(4, 3),
                StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(14) }, Content = lbl
            };
            string captured = name;
            var t = new TapGestureRecognizer();
            t.Tapped += (_, _) =>
            {
                bool on = _tags.Add(captured);
                if (!on) _tags.Remove(captured);
                chip.BackgroundColor = Color.FromArgb(on ? (_positiveBand ? "#047857" : "#DC2626") : "#F1F5F9");
                lbl.TextColor = Color.FromArgb(on ? "#FFFFFF" : "#475569");
            };
            chip.GestureRecognizers.Add(t);
            _chipRow.Add(chip);
        }
    }
}

// =====================================================================================
//  ReviewsSheet - the driver's "my ratings" list with comments
// =====================================================================================
public sealed class ReviewsSheet : SheetBase
{
    private TaskCompletionSource<bool>? _tcs;

    public ReviewsSheet() : base(bottom: true) { }

    protected override void OnScrimTapped() => _tcs?.TrySetResult(true);

    private static string Stars(int n) => new string('★', Math.Clamp(n, 0, 5)) + new string('☆', 5 - Math.Clamp(n, 0, 5));

    private static string Ago(long ms)
    {
        if (ms <= 0) return "Rent trip";
        var span = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeMilliseconds(ms);
        if (span.TotalMinutes < 1) return "just now";
        if (span.TotalHours < 1) return $"{(int)span.TotalMinutes} min ago";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours} h ago";
        return $"{(int)span.TotalDays} d ago";
    }

    public async Task ShowAsync(string plate, Func<Task<ReviewSummaryDto?>> load)
    {
        if (_tcs != null) return;
        _tcs = new TaskCompletionSource<bool>();
        Body.Children.Clear();
        Body.Add(HandleBar());
        Body.Add(Title("Ratings & Reviews"));
        Body.Add(Sub(plate));
        var content = new VerticalStackLayout { Spacing = 10 };
        content.Add(new Label { Text = "Loading...", HorizontalTextAlignment = TextAlignment.Center, TextColor = Color.FromArgb("#64748B") });
        Body.Add(new ScrollView { Content = content, MaximumHeightRequest = 470 });
        Body.Add(Pill("Close", "#0F2954", "#FFFFFF", () => _tcs?.TrySetResult(true)));

        var open = OpenAsync();
        ReviewSummaryDto? data = null;
        try { data = await load(); } catch { }
        await open;
        Fill(content, data);

        await _tcs.Task;
        await CloseAsync();
        _tcs = null;
    }

    private void Fill(VerticalStackLayout content, ReviewSummaryDto? d)
    {
        content.Children.Clear();
        if (d == null || d.Count == 0)
        {
            content.Add(new Label { Text = "⭐", FontSize = 38, HorizontalTextAlignment = TextAlignment.Center });
            content.Add(new Label { Text = "No ratings yet", FontSize = 15, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center, TextColor = Color.FromArgb("#0F2954") });
            content.Add(new Label { Text = "Commuters can rate you after they get off your vehicle.", FontSize = 12, HorizontalTextAlignment = TextAlignment.Center, TextColor = Color.FromArgb("#64748B") });
            return;
        }

        // summary: big average + distribution bars
        var head = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 16 };
        var big = new VerticalStackLayout
        {
            Spacing = 0, VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = d.Avg.ToString("0.0"), FontSize = 44, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#0F2954"), HorizontalTextAlignment = TextAlignment.Center },
                new Label { Text = Stars((int)Math.Round(d.Avg)), FontSize = 16, TextColor = Color.FromArgb("#F59E0B"), HorizontalTextAlignment = TextAlignment.Center },
                new Label { Text = $"{d.Count} rating{(d.Count == 1 ? "" : "s")}", FontSize = 11, TextColor = Color.FromArgb("#64748B"), HorizontalTextAlignment = TextAlignment.Center }
            }
        };
        head.Add(big, 0, 0);
        var bars = new VerticalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center };
        int max = Math.Max(1, d.Dist.Length == 0 ? 1 : d.Dist.Max());
        for (int star = 5; star >= 1; star--)
        {
            int n = star - 1 < d.Dist.Length ? d.Dist[star - 1] : 0;
            var r = new Grid { ColumnDefinitions = { new ColumnDefinition(new GridLength(26)), new ColumnDefinition(GridLength.Star), new ColumnDefinition(new GridLength(26)) }, ColumnSpacing = 6 };
            r.Add(new Label { Text = $"{star}★", FontSize = 11, TextColor = Color.FromArgb("#64748B") }, 0, 0);
            r.Add(new ProgressBar { Progress = (double)n / max, ProgressColor = Color.FromArgb("#F59E0B"), VerticalOptions = LayoutOptions.Center }, 1, 0);
            r.Add(new Label { Text = n.ToString(), FontSize = 11, TextColor = Color.FromArgb("#64748B"), HorizontalTextAlignment = TextAlignment.End }, 2, 0);
            bars.Add(r);
        }
        head.Add(bars, 1, 0);
        content.Add(head);

        foreach (var rv in d.Reviews)
        {
            var top = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
            top.Add(new VerticalStackLayout
            {
                Spacing = 0,
                Children =
                {
                    new Label { Text = rv.Name, FontSize = 13, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#0F2954") },
                    new Label { Text = Stars(rv.Stars), FontSize = 14, TextColor = Color.FromArgb("#F59E0B") }
                }
            }, 0, 0);
            top.Add(new Label { Text = Ago(rv.CreatedMs), FontSize = 11, TextColor = Color.FromArgb("#94A3B8"), VerticalOptions = LayoutOptions.Start }, 1, 0);

            var stack = new VerticalStackLayout { Spacing = 5 };
            stack.Add(top);
            if (rv.Tags.Count > 0)
            {
                var tagRow = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
                foreach (var t in rv.Tags)
                    tagRow.Add(new Border
                    {
                        BackgroundColor = Color.FromArgb(rv.Stars >= 4 ? "#ECFDF5" : "#FEF2F2"), StrokeThickness = 0,
                        Padding = new Thickness(8, 3), Margin = new Thickness(0, 0, 6, 4),
                        StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(10) },
                        Content = new Label { Text = t, FontSize = 10, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb(rv.Stars >= 4 ? "#047857" : "#B91C1C") }
                    });
                stack.Add(tagRow);
            }
            stack.Add(new Label
            {
                Text = string.IsNullOrWhiteSpace(rv.Comment) ? "No comment" : $"“{rv.Comment}”",
                FontSize = 12, FontAttributes = string.IsNullOrWhiteSpace(rv.Comment) ? FontAttributes.None : FontAttributes.Italic,
                TextColor = Color.FromArgb(string.IsNullOrWhiteSpace(rv.Comment) ? "#94A3B8" : "#334155")
            });

            content.Add(new Border
            {
                Content = stack, BackgroundColor = Color.FromArgb("#F8FAFC"), Stroke = Color.FromArgb("#E2E8F0"), StrokeThickness = 1,
                Padding = new Thickness(12, 10), StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(16) }
            });
        }
    }
}
