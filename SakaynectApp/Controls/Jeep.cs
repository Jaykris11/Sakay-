using Microsoft.Maui.Layouts;

namespace SakaynectApp.Controls;

/// <summary>
/// The logo: a jeepney with the word painted on its side. It is drawn in parts, so the wheels turn as far as it travels.
/// Commuters see it in navy, drivers in black. The nose points left, so it always drives left.
/// </summary>
public class Jeep : AbsoluteLayout
{
    // measured on the 706 x 276 drawing in brand/tools/build_brand.py, which prints the letter centres
    private const double W = 706, H = 276, Front = 120, Rear = 600, Axle = 224, Radius = 39, Tile = 96;
    private static readonly (string Name, double X)[] Letters = [("k", .2888), ("o", .4081), ("m", .5513), ("y", .6913), ("u", .8013), ("t", .8907)];

    private readonly AbsoluteLayout _cab = new() { AnchorY = 1 };
    private readonly Image _body = new(), _front = new() { Source = "jeep_wheel.png" }, _rear = new() { Source = "jeep_wheel.png" };
    private readonly List<Image> _letters = [];
    private string _role = "", _next = "";
    private double _k = 1;

    /// <summary>"commuter" or "driver".</summary>
    public string Role { get => _role; set { _role = _next = value; _body.Source = $"jeep_{value}.png"; } }

    /// <summary>Width of the jeepney; the height follows.</summary>
    public double Size
    {
        set
        {
            _k = value / W;
            (WidthRequest, HeightRequest) = (value, H * _k);
            this.SetLayoutBounds(_cab, new Rect(0, 0, value, H * _k));
            foreach (var part in _letters.Prepend(_body)) _cab.SetLayoutBounds(part, new Rect(0, 0, value, H * _k));
            foreach (var (wheel, x) in new[] { (_front, Front), (_rear, Rear) }) this.SetLayoutBounds(wheel, new Rect((x - Tile / 2) * _k, (Axle - Tile / 2) * _k, Tile * _k, Tile * _k));
        }
    }

    public Jeep()
    {
        _cab.Add(_body);
        foreach (var (name, x) in Letters)
        {
            var letter = new Image { Source = $"jeep_l_{name}.png", AnchorX = x, AnchorY = .46 };
            _letters.Add(letter);
            _cab.Add(letter);
        }
        Add(_cab);
        Add(_front);
        Add(_rear);
        Role = "commuter";
        Size = 300;
        SemanticProperties.SetDescription(this, "Komyut");
        Loaded += (_, _) => Idle();
        Unloaded += (_, _) => { this.AbortAnimation("idle"); this.AbortAnimation("drive"); };
    }

    /// <summary>An idling engine.</summary>
    private void Idle()
    {
        if (!Motion.On) return;
        void Shake(double v) => _body.TranslationY = v;
        new Animation { { 0, .5, new Animation(Shake, 0, -.8) }, { .5, 1, new Animation(Shake, -.8, 0) } }.Commit(this, "idle", length: 460, repeat: () => true);
    }

    private double Turn(double distance) => distance / (Radius * _k) * 180 / Math.PI;

    /// <summary>Drives to an offset from its place. False when another drive took over.</summary>
    private Task<bool> DriveAsync(double to, uint ms, Easing easing)
    {
        var done = new TaskCompletionSource<bool>();
        new Animation(x => { TranslationX = x; _front.Rotation = _rear.Rotation = Turn(x); }, TranslationX, to)
            .Commit(this, "drive", length: ms, easing: easing, finished: (_, canceled) => done.TrySetResult(!canceled));
        return done.Task;
    }

    private double Road => ((Parent as VisualElement)?.Width is > 0 and var w ? w : 500) / 2 + Width / 2 + 40;

    /// <summary>Comes in from the right and brakes, nose down.</summary>
    public async Task ArriveAsync()
    {
        if (!Motion.On) return;
        TranslationX = Road;
        if (!await DriveAsync(0, 720, Easing.CubicOut)) return;
        await _cab.RotateToAsync(-1.6, 90, Easing.CubicOut);
        await _cab.RotateToAsync(0, 380, Easing.SpringOut);
    }

    /// <summary>Leans back and drives off to the left.</summary>
    public async Task<bool> LeaveAsync()
    {
        if (!Motion.On) return true;
        _ = _cab.RotateToAsync(1.8, 140, Easing.CubicOut);
        var gone = await DriveAsync(-Road, 420, Easing.CubicIn);
        _cab.Rotation = 0;
        return gone;
    }

    /// <summary>One jeepney leaves and the other one arrives.</summary>
    public async Task BecomeAsync(string role)
    {
        if (_next == role) return;
        _next = role;
        if (!await LeaveAsync()) return;
        Role = _next;
        await ArriveAsync();
    }

    /// <summary>A bounce on its springs; the wheels stay on the road.</summary>
    public async Task BounceAsync()
    {
        if (!Motion.On) return;
        await _cab.TranslateToAsync(0, -9 * _k * 2, 110, Easing.CubicOut);
        await _cab.TranslateToAsync(0, 0, 420, Easing.BounceOut);
    }

    /// <summary>
    /// The intro. The system splash shows one wheel in the middle of the screen. It hops and rolls into place, the second wheel
    /// rolls out of it, the jeepney drops on top, and the name is painted on letter by letter.
    /// </summary>
    public void PrepareIntro(double wheelOnSplash)
    {
        if (!Motion.On) return;
        _cab.TranslationY = -620;
        foreach (var l in _letters) l.Scale = 0;
        _rear.Scale = 0;
        _rear.TranslationX = (Front - Rear) * _k;
        _front.Scale = wheelOnSplash / (2 * Radius * _k);
        (_front.TranslationX, _front.TranslationY) = ((W / 2 - Front) * _k, (H / 2 - Axle) * _k);
    }

    public async Task IntroAsync()
    {
        if (!Motion.On) { await Task.Delay(700); return; }
        await Task.Delay(120);
        await _front.ScaleYToAsync(.8, 110, Easing.CubicOut);
        _ = _front.ScaleYToAsync(1, 160, Easing.CubicOut);
        _ = _front.ScaleToAsync(1, 420, Easing.CubicInOut);
        _ = _front.RotateToAsync(Turn((Front - W / 2) * _k), 460, Easing.CubicOut);
        var x = _front.TranslationX;
        await _front.TranslateToAsync(x * .45, -80, 220, Easing.CubicOut);
        await _front.TranslateToAsync(0, 0, 200, Easing.CubicIn);
        _rear.Scale = 1;
        _ = _rear.RotateToAsync(Turn((Rear - Front) * _k), 420, Easing.CubicOut);
        _ = _rear.TranslateToAsync(0, 0, 420, Easing.CubicOut);
        await Task.Delay(200);

        await _cab.TranslateToAsync(0, 0, 260, Easing.CubicIn);
        _ = SettleAsync();
        await Task.Delay(120);
        foreach (var l in _letters)
        {
            _ = l.ScaleToAsync(1, 380, Easing.SpringOut);
            await Task.Delay(60);
        }
        await Task.Delay(620);
        (_front.Rotation, _rear.Rotation) = (0, 0);
    }

    private async Task SettleAsync()
    {
        await _cab.ScaleYToAsync(.86, 80, Easing.CubicOut);
        await _cab.ScaleYToAsync(1, 420, Easing.SpringOut);
    }
}
