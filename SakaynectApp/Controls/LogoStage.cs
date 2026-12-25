using Microsoft.Maui.Layouts;

namespace SakaynectApp.Controls;

/// <summary>
/// The intro. It starts as the system splash left it, with Jepoy alone in the middle. He jumps, the KOMYUT jeepney
/// races in under him, he lands in it, and they drive off together.
/// </summary>
public class LogoStage : AbsoluteLayout
{
    // measured on the 680 x 268 drawing in brand/tools/build_brand.py
    private const double K = .5, JeepY = 118;
    private static readonly double[] Wheels = [196, 513];

    private readonly Jepoy _jepoy = new() { Role = "plain" };
    private readonly AbsoluteLayout _jeep = new() { AnchorY = .82 }, _all = new();
    private readonly List<Image> _wheels = [];
    private readonly Image _eyes = new() { Source = "logo_eyes.png" };

    public LogoStage()
    {
        WidthRequest = 680 * K;
        HeightRequest = 300;
        Put(_all, this, new Rect(0, 0, 680 * K, 300));
        Put(_jepoy, _all, new Rect(340 * K - 84, 69, 168, 162));
        Put(_jeep, _all, new Rect(0, JeepY, 680 * K, 268 * K));
        Put(new Image { Source = "logo_body.png" }, _jeep, new Rect(0, 0, 680 * K, 268 * K));
        Put(_eyes, _jeep, new Rect(0, 0, 680 * K, 268 * K));
        foreach (var x in Wheels)
        {
            var wheel = new Image { Source = "logo_wheel.png" };
            _wheels.Add(wheel);
            Put(wheel, _jeep, new Rect((x - 40) * K, (218 - 40) * K, 80 * K, 80 * K));
        }
        if (Motion.On) _jeep.TranslationX = -900;
        else (_jepoy.Scale, _jepoy.TranslationY) = (.8, -52);
    }

    private static void Put(View v, AbsoluteLayout parent, Rect at)
    {
        parent.SetLayoutBounds(v, at);
        parent.Add(v);
    }

    private void Roll(double turns, uint ms, Easing easing) { foreach (var w in _wheels) _ = w.RelRotateToAsync(360 * turns, ms, easing); }

    public async Task PlayAsync()
    {
        if (!Motion.On) { await Task.Delay(500); return; }
        await Task.Delay(120);
        await Task.WhenAll(_jepoy.ScaleYToAsync(.8, 110, Easing.CubicOut), _jepoy.ScaleXToAsync(1.1, 110, Easing.CubicOut));
        _ = _jepoy.ScaleYToAsync(1.08, 120);
        _ = _jepoy.ScaleXToAsync(.94, 120);
        _ = _jepoy.ScaleToAsync(.8, 420, Easing.CubicInOut);
        _ = _jeep.TranslateToAsync(0, 0, 470, Easing.CubicOut);
        _jeep.Rotation = -3;
        Roll(3, 520, Easing.CubicOut);
        await _jepoy.TranslateToAsync(-14, -170, 250, Easing.CubicOut);
        await _jepoy.TranslateToAsync(-18, -46, 210, Easing.CubicIn);

        // he lands and the whole jeepney takes the weight
        _ = _jeep.RotateToAsync(0, 200, Easing.CubicOut);
        await Task.WhenAll(_jeep.ScaleYToAsync(.86, 70, Easing.CubicOut), _jeep.ScaleXToAsync(1.05, 70, Easing.CubicOut), _jepoy.TranslateToAsync(-18, -38, 70));
        _jepoy.Smile(true);
        await Task.WhenAll(_jeep.ScaleYToAsync(1, 380, Easing.SpringOut), _jeep.ScaleXToAsync(1, 380, Easing.SpringOut), _jepoy.TranslateToAsync(-18, -52, 380, Easing.SpringOut));
        await Task.Delay(330);
    }

    /// <summary>A little wheelie, and gone.</summary>
    public async Task LeaveAsync()
    {
        if (!Motion.On) return;
        _jepoy.Smile(false);
        _jepoy.Look(1, 0);
        (_all.AnchorX, _all.AnchorY) = (.28, .76);
        await Task.WhenAll(_all.TranslateToAsync(-16, 0, 130, Easing.CubicOut), _all.RotateToAsync(-7, 150, Easing.CubicOut));
        Roll(4, 420, Easing.CubicIn);
        await _all.TranslateToAsync(900, 0, 360, Easing.CubicIn);
    }
}
