using Microsoft.Maui.Layouts;

namespace SakaynectApp.Controls;

/// <summary>
/// The intro. The system splash shows only the o of the logo, a wheel with the blue "you are here" dot as its hub.
/// It hops into place, the other letters spring out from behind it, and Jepoy pops up on top of the word.
/// </summary>
public class LogoStage : AbsoluteLayout
{
    // measured on the 671 x 200 drawing in brand/tools/build_brand.py, which prints these centres
    private const double W = 300, H = W * 200 / 671, Top = 150, Hub = .2371, Big = 671 / W;
    private static readonly (string Name, double X)[] Letters = [("k", .0652), ("m", .4436), ("y", .6453), ("u", .8038), ("t", .9315)];

    private readonly AbsoluteLayout _word = new();
    private readonly Image _ring = Part("o", Hub), _hub = Part("hub", Hub);
    private readonly List<(Image View, double X)> _letters = [];
    private readonly Jepoy _jepoy = new() { Role = "plain" };

    private static Image Part(string name, double x) => new() { Source = $"logo_{name}.png", AnchorX = x, AnchorY = .5 };

    public LogoStage()
    {
        WidthRequest = W;
        HeightRequest = 2 * Top + H;   // the word sits in the middle, where the splash left the o
        Put(_jepoy, this, new Rect(W * .5 - 62, Top + H * .25 - 112, 124, 120));
        Put(_word, this, new Rect(0, Top, W, H));
        foreach (var (name, x) in Letters)
        {
            var letter = Part(name, x);
            _letters.Add((letter, x));
            Put(letter, _word, new Rect(0, 0, W, H));
        }
        Put(_ring, _word, new Rect(0, 0, W, H));
        Put(_hub, _word, new Rect(0, 0, W, H));
        if (!Motion.On) return;
        _jepoy.Scale = 0;
        foreach (var (view, x) in _letters) { view.Scale = 0; view.TranslationX = (Hub - x) * W; }
        foreach (var v in new[] { _ring, _hub }) { v.Scale = Big; v.TranslationX = (.5 - Hub) * W; }
    }

    private static void Put(View v, AbsoluteLayout parent, Rect at)
    {
        parent.SetLayoutBounds(v, at);
        parent.Add(v);
    }

    private Task Wheel(Func<View, Task> move) => Task.WhenAll(move(_ring), move(_hub));

    public async Task PlayAsync()
    {
        if (!Motion.On) { await Task.Delay(500); return; }
        await Task.Delay(120);
        await Wheel(v => v.ScaleYToAsync(.78, 110, Easing.CubicOut));
        _ = Wheel(v => v.ScaleYToAsync(1, 160, Easing.CubicOut));
        _ = Wheel(v => v.ScaleToAsync(1, 400, Easing.CubicInOut));
        await Wheel(v => v.TranslateToAsync((.5 - Hub) * W * .4, -92, 210, Easing.CubicOut));
        await Wheel(v => v.TranslateToAsync(0, 0, 190, Easing.CubicIn));

        // it lands, and the letters jump out of it, nearest first
        _ = Wheel(async v => { await v.ScaleYToAsync(.8, 60); await v.ScaleYToAsync(1, 320, Easing.SpringOut); });
        foreach (var (view, x) in _letters.OrderBy(l => Math.Abs(l.X - Hub)))
        {
            _ = view.ScaleToAsync(1, 360, Easing.SpringOut);
            _ = view.TranslateToAsync(0, 0, 360, Easing.SpringOut);
            await Task.Delay(45);
        }
        await Task.Delay(130);
        _ = _jepoy.ScaleToAsync(1, 420, Easing.SpringOut);
        _jepoy.Look(-1, 1);   // at the dot, which looks back
        await _hub.TranslateToAsync(5, -4, 200, Easing.CubicOut);
        await Task.Delay(300);
        _jepoy.Look(0, 0);
        _jepoy.Smile(true);
        await _hub.TranslateToAsync(0, 0, 160, Easing.CubicOut);
        await Task.Delay(260);
    }

    /// <summary>The word drops away and Jepoy goes with it.</summary>
    public async Task LeaveAsync()
    {
        if (!Motion.On) return;
        await this.TranslateToAsync(0, -18, 110, Easing.CubicOut);
        _ = _word.TranslateToAsync(0, 700, 300, Easing.CubicIn);
        await Task.Delay(60);
        await _jepoy.TranslateToAsync(0, 760, 300, Easing.CubicIn);
    }
}
