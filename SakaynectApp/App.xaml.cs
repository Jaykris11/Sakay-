using SakaynectApp.Pages;
using SakaynectApp.Services;

namespace SakaynectApp;

public partial class App : Application
{
    public static ApiClient Api { get; } = new();

    public App()
    {
        InitializeComponent();
        UserAppTheme = AppTheme.Light;
        Api.SessionExpired += () => MainThread.BeginInvokeOnMainThread(() => SignOut("Your session ended. Log in again."));
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new SplashPage()) { Title = "Komyut" };
        if (DeviceInfo.Idiom == DeviceIdiom.Desktop)
        {
            window.Width = 440;
            window.Height = 880;
            window.MinimumWidth = 360;
            window.MinimumHeight = 600;
        }
        return window;
    }

    /// <summary>Replaces the whole screen, so Back never returns to login or splash.</summary>
    public static void Show(Page page) => Current!.Windows[0].Page = page;

    private static bool _signingOut;

    public static async void SignOut(string? message = null)
    {
        if (_signingOut || Current!.Windows[0].Page is LoginPage) return;
        _signingOut = true;
        try
        {
            Api.Forget();
            if (Current.Windows[0].Page is HomePage home)
            {
                home.Shutdown();
                // WinUI crashes if a WebView is removed while it is still starting (an expired session at launch does this)
                await Task.WhenAny(home.MapSettled, Task.Delay(5000));
            }
            Show(new LoginPage(message));
        }
        finally { _signingOut = false; }
    }

    protected override void OnSleep() => (Windows.FirstOrDefault()?.Page as HomePage)?.Pause();
    protected override void OnResume() => (Windows.FirstOrDefault()?.Page as HomePage)?.Resume();
}
