using SakaynectApp.Controls;
using SakaynectApp.Services;

namespace SakaynectApp.Pages;

public partial class LoginPage : ContentPage
{
    private bool _driver, _registering, _shown;
    private List<Terminal> _terminals = [];

    public LoginPage(string? notice = null)
    {
        InitializeComponent();
        _driver = Preferences.Get("komyut_role", "COMMUTER") == "DRIVER";
        foreach (var (entry, box) in new (VisualElement, Border)[] { (NameEntry, NameBox), (EmailEntry, EmailBox), (PasswordEntry, PasswordBox), (TerminalPicker, TerminalBox), (PlateEntry, PlateBox) })
        {
            entry.Focused += (_, _) => { box.Stroke = Color.FromArgb("#0B2265"); box.BackgroundColor = Colors.White; };
            entry.Unfocused += (_, _) => { box.Stroke = Color.FromArgb("#DDE2EE"); box.BackgroundColor = Color.FromArgb("#F3F5FA"); };
        }
        Logo.Role = _driver ? "driver" : "commuter";
        Refresh();
        Say(_driver ? "Byahe na!" : "Saan tayo?");
        ShowNotice(notice);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_shown) return;
        _shown = true;
        if (Motion.On)
        {
            Sheet.TranslationY = 420;
            Logo.TranslationX = 700;
            Bubble.Scale = 0;
            _ = Sheet.TranslateToAsync(0, 0, 420, Easing.CubicOut);
            await Task.Delay(160);
            await Logo.ArriveAsync();
            Bubble.Pop(0);
        }
    }

    // ---------- what the jeepney says ----------

    private void Say(string text)
    {
        if (BubbleText.Text == text) return;
        BubbleText.Text = text;
        if (_shown) Bubble.Pop(.3);
    }

    private void OnTabsSized(object? s, EventArgs e) => MoveThumb(false);

    private void MoveThumb(bool animate)
    {
        var x = _driver ? Tabs.Width / 2 : 0;
        if (Tabs.Width <= 0) return;
        if (animate && Motion.On) _ = Thumb.TranslateToAsync(x, 0, 260, Easing.CubicOut);
        else Thumb.TranslationX = x;
    }

    private void Refresh()
    {
        Heading.Text = _registering ? "Hop on" : "Welcome back";
        Submit.Text = _registering ? "Create account" : "Log in";
        SwitchMode.Text = _registering ? "I already have an account" : "New here? Create an account";
        PasswordHint.IsVisible = _registering;
        NameGroup.IsVisible = _registering;
        DriverGroup.IsVisible = _registering && _driver;
        Tab(CommuterTab, !_driver);
        Tab(DriverTab, _driver);
        MoveThumb(_shown);
        ShowNotice(null);
    }

    private static void Tab(Button b, bool on)
    {
        b.TextColor = on ? Colors.White : Color.FromArgb("#555B69");
        SemanticProperties.SetHint(b, on ? "Selected" : "");
    }

    private void ShowNotice(string? text)
    {
        Notice.IsVisible = !string.IsNullOrEmpty(text);
        NoticeText.Text = text;
        if (!Notice.IsVisible) return;
        SemanticScreenReader.Announce(text!);
        if (_shown) { _ = Notice.ShakeAsync(); Say("Ay, teka!"); }
    }

    private async Task SetRoleAsync(bool driver)
    {
        if (_driver == driver) return;
        _driver = driver;
        Refresh();
        Say(driver ? "Byahe na!" : "Saan tayo?");
        _ = Logo.BecomeAsync(driver ? "driver" : "commuter");
        if (DriverGroup.IsVisible) DriverGroup.Enter(0, 24);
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
        Say(_registering ? "Sakay na!" : "Saan tayo?");
        _ = Logo.BounceAsync();
        Form.Enter(0, 26);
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
            Say("Tara!");
            await Logo.LeaveAsync();
            App.Show(new HomePage(welcome: _registering));
        }
        catch (ApiException x) { ShowNotice(x.Message); }
        finally
        {
            Busy.IsRunning = false;
            Submit.IsEnabled = true;
        }
    }
}
