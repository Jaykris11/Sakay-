namespace SakaynectApp.Pages;

/// <summary>Carries on from the native splash, which shows one wheel of the jeepney on the same white. The saved session loads meanwhile.</summary>
public partial class SplashPage : ContentPage
{
    private bool _started;

    public SplashPage()
    {
        InitializeComponent();
        Logo.PrepareIntro(78);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_started) return;
        _started = true;
        var restoring = App.Api.RestoreAsync();
        await Logo.IntroAsync();
        var signedIn = await restoring;
        await Logo.LeaveAsync();
        App.Show(signedIn ? new HomePage() : new LoginPage());
    }
}
