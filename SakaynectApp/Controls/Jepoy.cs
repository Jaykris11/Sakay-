namespace SakaynectApp.Controls;

/// <summary>Jepoy the jeepney, drawn in layers so he can blink, look around, wave and hide his eyes.</summary>
public class Jepoy : Grid
{
    private readonly Image _body = Layer("body"), _eyes = Layer("eyes"), _lids = Layer("lids"), _blink = Layer("blink"), _happy = Layer("happy"),
        _arms = Layer("arms"), _armL = Layer("arm_l"), _wave = Layer("wave"), _hide = Layer("hide");
    private IDispatcherTimer? _clock;
    private bool _hiding, _smiling, _waving;
    private int _next;

    /// <summary>Without arms he fits inside the wordmark.</summary>
    public bool ShowArms { get; set; } = true;

    private static Image Layer(string name) => new() { Source = $"jepoy_{name}.png", Aspect = Aspect.AspectFit, InputTransparent = true };

    public Jepoy()
    {
        AnchorY = 1;   // he squashes against the road, not around his middle
        (_wave.AnchorX, _wave.AnchorY) = (.81, .67);   // his elbow
        foreach (var l in new[] { _body, _eyes, _lids, _blink, _happy, _armL, _wave, _arms, _hide }) Add(l);
        Draw();
        AutomationProperties.SetIsInAccessibleTree(this, false);
        Loaded += (_, _) => Start();
        Unloaded += (_, _) => { _clock?.Stop(); this.AbortAnimation("idle"); };
    }

    private void Draw(bool blink = false)
    {
        var closed = _hiding || _smiling || blink;
        _eyes.IsVisible = _lids.IsVisible = !closed;
        _blink.IsVisible = blink && !_hiding && !_smiling;
        _happy.IsVisible = _smiling && !_hiding;
        _hide.IsVisible = _hiding;
        _arms.IsVisible = ShowArms && !_hiding && !_waving;
        _armL.IsVisible = _wave.IsVisible = ShowArms && !_hiding && _waving;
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
        new Animation { { 0, .5, new Animation(v => _body.TranslationY = v, 0, -1.2) }, { .5, 1, new Animation(v => _body.TranslationY = v, -1.2, 0) } }
            .Commit(this, "idle", length: 520, repeat: () => true);
    }

    /// <summary>-1 to 1 on each axis.</summary>
    public void Look(double x, double y)
    {
        var k = Width > 0 ? Width / 280 : .5;
        _ = _eyes.TranslateToAsync(x * 11 * k, y * 7 * k, 160, Easing.CubicOut);
    }

    public void Hide(bool on)
    {
        if (_hiding == on) return;
        _hiding = on;
        Draw();
        if (on) _hide.Pop(.86, 260);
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
