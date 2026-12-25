namespace SakaynectApp.Controls;

/// <summary>
/// Jepoy the jeepney, drawn in layers so he can blink, look around, wave and hide his eyes.
/// He dresses for who is using the app: headphones and a phone for commuters, a cap and moustache for drivers.
/// </summary>
public class Jepoy : Grid
{
    private readonly Image _body = Layer(), _eyes = Layer("eyes"), _blink = Layer(), _happy = Layer(), _top = Layer(),
        _arms = Layer(), _armL = Layer(), _wave = Layer("wave"), _hands = Layer("hands");
    private IDispatcherTimer? _clock;
    private bool _hiding, _smiling, _waving;
    private int _next;
    private const double W = 300;
    private string _role = "";

    /// <summary>"commuter", "driver", or "plain" for the brand character without a costume or arms.</summary>
    public string Role
    {
        get => _role;
        set
        {
            if (_role == value) return;
            _role = value;
            foreach (var (image, part) in new[] { (_body, "body"), (_blink, "blink"), (_happy, "happy"), (_top, "top") }) image.Source = $"jepoy_{value}_{part}.png";
            if (HasArms) (_arms.Source, _armL.Source) = ($"jepoy_{value}_arms.png", $"jepoy_{value}_arm_l.png");
            Draw();
        }
    }

    private bool HasArms => _role != "plain";

    private static Image Layer(string? name = null) => new() { Source = name == null ? null : $"jepoy_{name}.png", Aspect = Aspect.AspectFit, InputTransparent = true };

    public Jepoy()
    {
        AnchorY = 1;   // he squashes against the road, not around his middle
        (_wave.AnchorX, _wave.AnchorY) = (.84, .66);   // his elbow
        foreach (var l in new[] { _body, _eyes, _blink, _happy, _top, _armL, _wave, _arms, _hands }) Add(l);
        Role = "commuter";
        AutomationProperties.SetIsInAccessibleTree(this, false);
        Loaded += (_, _) => Start();
        Unloaded += (_, _) => { _clock?.Stop(); this.AbortAnimation("idle"); };
    }

    private void Draw(bool blink = false)
    {
        _eyes.IsVisible = !(_hiding || _smiling || blink);
        _blink.IsVisible = _hiding || blink && !_smiling;
        _happy.IsVisible = _smiling && !_hiding;
        _hands.IsVisible = _hiding;
        _arms.IsVisible = HasArms && !_hiding && !_waving;
        _armL.IsVisible = _wave.IsVisible = HasArms && !_hiding && _waving;
    }

    /// <summary>Ducks down as one character and springs up as the other.</summary>
    public async Task BecomeAsync(string role)
    {
        if (_role == role) return;
        if (!Motion.On) { Role = role; return; }
        await Task.WhenAll(this.ScaleYToAsync(.25, 130, Easing.CubicIn), this.ScaleXToAsync(1.25, 130, Easing.CubicIn));
        Role = role;
        await Task.WhenAll(this.ScaleYToAsync(1, 420, Easing.SpringOut), this.ScaleXToAsync(1, 420, Easing.SpringOut));
    }

    private void Start()
    {
        Draw();
        if (!Motion.On || _clock != null && _clock.IsRunning) return;
        _clock = Dispatcher.CreateTimer();
        _clock.Interval = TimeSpan.FromMilliseconds(140);
        _next = Random.Shared.Next(12, 28);
        _clock.Tick += (_, _) =>
        {
            _next--;
            if (_next == 0) Draw(blink: true);
            else if (_next < 0) { Draw(); _next = Random.Shared.Next(14, 34); }
        };
        _clock.Start();
        // an idling engine
        void Shake(double v) => _body.TranslationY = _blink.TranslationY = _happy.TranslationY = _top.TranslationY = v;
        new Animation { { 0, .5, new Animation(Shake, 0, -1.1) }, { .5, 1, new Animation(Shake, -1.1, 0) } }
            .Commit(this, "idle", length: 520, repeat: () => true);
    }

    /// <summary>-1 to 1 on each axis.</summary>
    public void Look(double x, double y)
    {
        var k = Width > 0 ? Width / W : .5;
        _ = _eyes.TranslateToAsync(x * 13 * k, y * 9 * k, 160, Easing.CubicOut);
    }

    public void Hide(bool on)
    {
        if (_hiding == on) return;
        _hiding = on;
        Draw();
        if (on) _hands.Pop(.86, 260);
    }

    public void Smile(bool on) { _smiling = on; Draw(); }

    public async Task WaveAsync(int times = 2)
    {
        if (_waving || _hiding || !Motion.On) return;
        _waving = true;
        Draw();
        for (int i = 0; i < times; i++) { await _wave.RotateToAsync(14, 150, Easing.SinInOut); await _wave.RotateToAsync(-10, 150, Easing.SinInOut); }
        await _wave.RotateToAsync(0, 120);
        _waving = false;
        Draw();
    }

    public async Task HopAsync(double height = 26)
    {
        if (!Motion.On) return;
        await Task.WhenAll(this.ScaleYToAsync(.84, 90, Easing.CubicOut), this.ScaleXToAsync(1.08, 90, Easing.CubicOut));
        _ = this.ScaleYToAsync(1.08, 130, Easing.CubicOut);
        _ = this.ScaleXToAsync(.96, 130, Easing.CubicOut);
        await this.TranslateToAsync(TranslationX, -height, 150, Easing.CubicOut);
        await this.TranslateToAsync(TranslationX, 0, 130, Easing.CubicIn);
        await Task.WhenAll(this.ScaleYToAsync(.88, 60), this.ScaleXToAsync(1.06, 60));
        await Task.WhenAll(this.ScaleYToAsync(1, 260, Easing.SpringOut), this.ScaleXToAsync(1, 260, Easing.SpringOut));
    }
}
