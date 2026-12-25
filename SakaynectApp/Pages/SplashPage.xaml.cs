namespace SakaynectApp.Pages;

/// <summary>
/// The native splash shows the same jeepney on the same blue, so this carries on from it: the jeepney pulls up,
/// drives its route to the stop, and the name appears. About 1.2 s, while the saved session loads.
/// </summary>
public partial class SplashPage : ContentPage
{
    private bool _started;

    public SplashPage() => InitializeComponent();

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_started) return;
        _started = true;
        var restoring = App.Api.RestoreAsync();
        await PlayAsync();
        var signedIn = await restoring;
        await Root.FadeToAsync(0, 140);
        App.Show(signedIn ? new HomePage() : new LoginPage());
    }

    private async Task PlayAsync()
    {
        _ = Start.ScaleToAsync(1, 160, Easing.CubicOut);
        await Jeep.TranslateToAsync(-71, 0, 260, Easing.CubicOut);
        var bounce = new Animation(v => Jeep.TranslationY = -Math.Abs(Math.Sin(v)) * 5, 0, Math.PI * 3);
        bounce.Commit(this, "bounce", length: 560);
        await Task.WhenAll(Road.ScaleXToAsync(1, 560, Easing.CubicInOut), Jeep.TranslateToAsync(71, 0, 560, Easing.CubicInOut));
        await Task.WhenAll(End.ScaleToAsync(1, 220, Easing.SpringOut), Word.FadeToAsync(1, 240), Jeep.TranslateToAsync(0, 0, 260, Easing.CubicInOut));
        await Task.Delay(120);
    }
}
