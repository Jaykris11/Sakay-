using SakaynectApp.Services;

namespace SakaynectApp.Pages;

public partial class LoginPage : ContentPage
{
    private bool _driver, _registering;
    private List<Terminal> _terminals = [];

    public LoginPage(string? notice = null)
    {
        InitializeComponent();
        _driver = Preferences.Get("komyut_role", "COMMUTER") == "DRIVER";
        Refresh();
        ShowNotice(notice);
    }

    private void Refresh()
    {
        Heading.Text = _registering ? "Create your account" : "Log in";
        Submit.Text = _registering ? "Create account" : "Log in";
        SwitchMode.Text = _registering ? "I already have an account" : "Create an account";
        PasswordLabel.Text = _registering ? "Password, at least 8 characters" : "Password";
        NameGroup.IsVisible = _registering;
        DriverGroup.IsVisible = _registering && _driver;
        RoleArt.Source = _driver ? "login_tricycle.png" : "login_jeepney.png";
        Tab(CommuterTab, !_driver);
        Tab(DriverTab, _driver);
        ShowNotice(null);
    }

    private static void Tab(Button b, bool on)
    {
        b.BackgroundColor = on ? Colors.White : Colors.Transparent;
        b.TextColor = Color.FromArgb(on ? "#1733C9" : "#56607D");
        SemanticProperties.SetHint(b, on ? "Selected" : "");
    }

    private void ShowNotice(string? text)
    {
        Notice.IsVisible = !string.IsNullOrEmpty(text);
        NoticeText.Text = text;
        if (Notice.IsVisible) SemanticScreenReader.Announce(text!);
    }

    private async Task SetRoleAsync(bool driver)
    {
        _driver = driver;
        Refresh();
        await LoadTerminalsAsync();
    }

    private async Task LoadTerminalsAsync()
    {
        if (!_registering || !_driver || _terminals.Count > 0) return;
        try
        {
            _terminals = await App.Api.TerminalsAsync();
            TerminalPicker.ItemsSource = _terminals.Select(t => $"{t.Name} ({t.VehicleType.ToLowerInvariant()})").ToList();
        }
        catch (ApiException e) { ShowNotice(e.Message); }
    }

    private async void OnCommuter(object? s, EventArgs e) => await SetRoleAsync(false);
    private async void OnDriver(object? s, EventArgs e) => await SetRoleAsync(true);

    private async void OnSwitchMode(object? s, EventArgs e)
    {
        _registering = !_registering;
        Refresh();
        await LoadTerminalsAsync();
    }

    private void OnTogglePassword(object? s, EventArgs e)
    {
        PasswordEntry.IsPassword = !PasswordEntry.IsPassword;
        Eye.Source = PasswordEntry.IsPassword ? "ic_eye.png" : "ic_eyeoff.png";
        SemanticProperties.SetDescription(Eye, PasswordEntry.IsPassword ? "Show password" : "Hide password");
    }

    private void OnNameDone(object? s, EventArgs e) => EmailEntry.Focus();
    private void OnEmailDone(object? s, EventArgs e) => PasswordEntry.Focus();
    private void OnPasswordDone(object? s, EventArgs e) { if (!DriverGroup.IsVisible) OnSubmit(s, e); }

    private string? Problem()
    {
        var email = EmailEntry.Text?.Trim() ?? "";
        if (_registering && string.IsNullOrWhiteSpace(NameEntry.Text)) return "Enter your full name.";
        if (!email.Contains('@') || !email.Contains('.')) return "Enter a valid email address.";
        if (string.IsNullOrEmpty(PasswordEntry.Text)) return "Enter your password.";
        if (!_registering) return null;
        if (PasswordEntry.Text.Length < 8) return "Use a password with at least 8 characters.";
        if (_driver && TerminalPicker.SelectedIndex < 0) return "Choose your terminal or TODA.";
        if (_driver && string.IsNullOrWhiteSpace(PlateEntry.Text)) return "Enter your vehicle's plate number.";
        return null;
    }

    private async void OnSubmit(object? s, EventArgs e)
    {
        if (Busy.IsRunning) return;
        ShowNotice(Problem());
        if (Notice.IsVisible) return;

        Busy.IsRunning = true;
        Submit.IsEnabled = false;
        PasswordEntry.Unfocus();
        var role = _driver ? "DRIVER" : "COMMUTER";
        try
        {
            if (_registering)
                await App.Api.RegisterAsync(NameEntry.Text!.Trim(), EmailEntry.Text!.Trim(), PasswordEntry.Text!, role,
                    _driver ? PlateEntry.Text!.Trim().ToUpperInvariant() : null, _driver ? _terminals[TerminalPicker.SelectedIndex].Name : null);
            else
                await App.Api.LoginAsync(EmailEntry.Text!.Trim(), PasswordEntry.Text!, role);
            Preferences.Set("komyut_role", role);
            App.Show(new HomePage());
        }
        catch (ApiException x) { ShowNotice(x.Message); }
        finally
        {
            Busy.IsRunning = false;
            Submit.IsEnabled = true;
        }
    }
}
