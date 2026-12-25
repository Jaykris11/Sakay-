using Microsoft.Maui.Layouts;

namespace SakaynectApp.Controls;

/// <summary>The wordmark as separate pieces, with a live Jepoy as the O. Positions match wordmark() in brand/tools/build_brand.py.</summary>
public class LogoStage : AbsoluteLayout
{
    private const double K = .66, JepoyX = 70.9, JepoyWidth = 128.8;
    private static readonly (string Name, double X, double Y, double W, double Turn)[] Letters =
        [("k", 0, 37, 91, -6), ("m", 171.9, 33, 108, 4), ("y", 262.9, 30, 90, -3), ("u", 335.7, 32, 93, 4), ("t", 411.3, 36, 85, -4)];

    private readonly List<Image> _letters = [];
    private readonly Jepoy _jepoy = new() { ShowArms = false };

    public LogoStage()
    {
        WidthRequest = 497 * K;
        HeightRequest = 148 * K;
        foreach (var l in Letters)
        {
            var image = new Image { Source = $"logo_{l.Name}.png", Aspect = Aspect.AspectFit, Rotation = l.Turn };
            this.SetLayoutBounds(image, new Rect(l.X * K, l.Y * K, l.W * K, 110 * K));
            Add(image);
            _letters.Add(image);
        }
        this.SetLayoutBounds(_jepoy, new Rect(JepoyX * K, 8 * K, JepoyWidth * K, 110.4 * K));
        Add(_jepoy);
    }

    /// <summary>
    /// Starts as the system splash left it, with Jepoy alone in the middle. He jumps, lands where the O belongs,
    /// and the landing throws the other letters out from behind him. About 1.5 s.
    /// </summary>
    public async Task PlayAsync()
    {
        if (!Motion.On) { await Task.Delay(400); return; }
        var middle = (497 / 2.0 - JepoyX - JepoyWidth / 2) * K;
        (_jepoy.TranslationX, _jepoy.TranslationY, _jepoy.Scale) = (middle, 40, 1.98);
        foreach (var l in _letters) { l.Scale = 0; l.Opacity = 0; }

        await Task.Delay(120);
        await Task.WhenAll(_jepoy.ScaleYToAsync(.86, 120, Easing.CubicOut), _jepoy.ScaleXToAsync(1.08, 120, Easing.CubicOut));
        _ = _jepoy.ScaleYToAsync(1.1, 140);
        _ = _jepoy.ScaleXToAsync(.95, 140);
        _ = _jepoy.ScaleToAsync(1, 400, Easing.CubicInOut);
        await _jepoy.TranslateToAsync(middle * .45, -74, 210, Easing.CubicOut);
        await _jepoy.TranslateToAsync(0, 0, 190, Easing.CubicIn);

        var burst = Letters.Select(async (l, i) =>
        {
            var image = _letters[i];
            image.TranslationX = (JepoyX + JepoyWidth / 2 - l.X - l.W / 2) * K;
            await Task.Delay(Math.Max(0, i - 1) * 45);
            image.Opacity = 1;
            await Task.WhenAll(image.TranslateToAsync(0, 0, 330, Easing.CubicOut), image.ScaleToAsync(1, 430, Easing.SpringOut));
        }).ToList();
        await Task.WhenAll(_jepoy.ScaleYToAsync(.78, 70, Easing.CubicOut), _jepoy.ScaleXToAsync(1.14, 70, Easing.CubicOut));
        await Task.WhenAll(_jepoy.ScaleYToAsync(1, 380, Easing.SpringOut), _jepoy.ScaleXToAsync(1, 380, Easing.SpringOut));
        _jepoy.Smile(true);
        await Task.WhenAll(burst);
        await Task.Delay(260);
    }
}
