namespace SakaynectApp.Pages;

/// <summary>Carries on from the native splash, which shows the same mascot on the same yellow. The saved session loads meanwhile.</summary>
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
        await Logo.PlayAsync();
        var signedIn = await restoring;
        await Logo.LeaveAsync();
        App.Show(signedIn ? new HomePage() : new LoginPage());
    }
}
