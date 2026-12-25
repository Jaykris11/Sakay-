namespace SakaynectApp.Controls;

/// <summary>Small shared movements. Everything stays still when the device asks for less motion.</summary>
public static class Motion
{
    /// <summary>Android's own setting already stops MAUI animations; Windows has to be asked.</summary>
    public static bool On { get; } =
#if WINDOWS
        new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
#elif ANDROID
        Android.Animation.ValueAnimator.AreAnimatorsEnabled();
#else
        true;
#endif

    /// <summary>Every button gives a little under the finger.</summary>
    public static void AddPress(object view)
    {
        if (!On) return;
        if (view is Button b) { b.Pressed -= Down; b.Pressed += Down; b.Released -= Up; b.Released += Up; }
        else if (view is ImageButton i) { i.Pressed -= Down; i.Pressed += Down; i.Released -= Up; i.Released += Up; }
    }

    private static void Down(object? s, EventArgs e) => _ = ((View)s!).ScaleToAsync(.94, 70, Easing.CubicOut);
    private static void Up(object? s, EventArgs e) => _ = ((View)s!).ScaleToAsync(1, 260, Easing.SpringOut);

    /// <summary>Appears by growing past its size and settling.</summary>
    public static void Pop(this View v, double from = .6, uint ms = 380)
    {
        if (!On) return;
        v.CancelAnimations();
        v.Scale = from;
        _ = v.ScaleToAsync(1, ms, Easing.SpringOut);
    }

    /// <summary>Slides in from an offset while fading in.</summary>
    public static void Enter(this View v, double x, double y, uint ms = 280)
    {
        if (!On) return;
        v.CancelAnimations();
        (v.TranslationX, v.TranslationY, v.Opacity) = (x, y, 0);
        _ = v.TranslateToAsync(0, 0, ms, Easing.CubicOut);
        _ = v.FadeToAsync(1, ms * 2 / 3);
    }

    public static async Task ShakeAsync(this View v)
    {
        if (!On) return;
        foreach (var x in new[] { -9, 8, -6, 4, 0 }) await v.TranslateToAsync(x, v.TranslationY, 55);
    }
}
