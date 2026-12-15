using SakaynectApp.Services;

namespace SakaynectApp.Pages;

public partial class LoginPage : ContentPage
{
    private readonly AuthApiService _authApi;
    private string _selectedRole = "COMMUTER";
    private bool _isSignUpMode;
    private bool _isBusy;
    private bool _isAnimating;
    private bool _hasShownSplash;

    public LoginPage(AuthApiService authApi)
    {
        InitializeComponent();
        _authApi = authApi;
        SizeChanged += OnPageSizeChanged;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        UpdateResponsiveLayout();
        StartAnimations();

        if (!_hasShownSplash)
        {
            _hasShownSplash = true;
            await RunSplashLoadingAsync();
        }

        await ShowRolePopupAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _isAnimating = false;
        this.AbortAnimation("ConvoyLoop");
        this.AbortAnimation("BounceLoop");
        this.AbortAnimation("ClothWaveLoop");
    }

    private async Task RunSplashLoadingAsync()
    {
        LoadingOverlay.IsVisible = true;
        LoadingOverlay.Opacity = 1;

        SplashWordmark.Opacity = 0;
        SplashWordmark.TranslationY = 14;
        SplashWordmark.Scale = 0.92;
        _ = Task.WhenAll(
            SplashWordmark.FadeTo(1, 550, Easing.CubicOut),
            SplashWordmark.TranslateTo(0, 0, 650, Easing.SpringOut),
            SplashWordmark.ScaleTo(1.0, 650, Easing.SpringOut)
        );

        var vehicles = new[] { SplashJeepney, SplashBus, SplashTricycle };
        for (int i = 0; i < vehicles.Length; i++)
        {
            var current = vehicles[i];
            if (i > 0)
            {
                var prev = vehicles[i - 1];
                _ = Task.WhenAll(prev.FadeTo(0, 260), prev.TranslateTo(165, 0, 420, Easing.CubicIn));
                current.TranslationX = -165;
                current.Opacity = 0;
                await Task.WhenAll(current.FadeTo(1, 280), current.TranslateTo(0, 0, 540, Easing.CubicOut));
            }
            await Task.Delay(520);
        }

        await LoadingOverlay.FadeTo(0, 260, Easing.CubicOut);
        LoadingOverlay.IsVisible = false;
    }

    private void StartAnimations()
    {
        if (_isAnimating) return;
        _isAnimating = true;

        // Continuous 1:1 3-Vehicle Convoy + Drifting Clouds
        var convoyAnim = new Animation(v =>
        {
            MainConvoy.TranslationX = -230 + (v * 560);
            RoadCloud1.TranslationX = 320 - (v * 400);
            RoadCloud2.TranslationX = 210 - (v * 320);
        });
        convoyAnim.Commit(this, "ConvoyLoop", 16, 4500, Easing.Linear, repeat: () => _isAnimating);

        // Suspension bounce + Mascot float + Tow-bus rumble
        var bounceAnim = new Animation(v =>
        {
            double rad = v * Math.PI * 2;
            ConvoyBus.TranslationY = Math.Sin(rad * 6) * 1.8;
            ConvoyJeepney.TranslationY = Math.Sin((rad * 8) + 1) * 2.4;
            ConvoyTricycle.TranslationY = Math.Sin((rad * 10) + 2) * 2.0;
            BannerTowBus.TranslationY = Math.Sin(rad * 6) * 1.3;
            MascotImage.TranslationY = Math.Sin(rad) * 6.0;
            MascotImage.Rotation = Math.Sin(rad) * 0.8;
        });
        bounceAnim.Commit(this, "BounceLoop", 16, 2800, Easing.Linear, repeat: () => _isAnimating);

        // Smooth invisible-box marquee glide for the "Login" cloth banner + tow bus
        // Enters from left (-165 -> 0), pauses, exits right (0 -> 210), then reappears on left
        _ = Task.Run(async () =>
        {
            while (_isAnimating)
            {
                await MainThread.InvokeOnMainThreadAsync(async () =>
                {
                    if (!_isAnimating) return;
                    LoginBannerGroup.TranslationX = -165;
                    await LoginBannerGroup.TranslateToAsync(0, 0, 750, Easing.CubicOut);
                });
                await Task.Delay(2200);
                if (!_isAnimating) break;
                await MainThread.InvokeOnMainThreadAsync(async () =>
                {
                    if (!_isAnimating) return;
                    await LoginBannerGroup.TranslateToAsync(220, 0, 750, Easing.CubicIn);
                });
                await Task.Delay(150);
            }
        });
    }

    private void OnPageSizeChanged(object? sender, EventArgs e) => UpdateResponsiveLayout();

    private void UpdateResponsiveLayout()
    {
        if (Width <= 0) return;

        bool isWide = Width >= 760;
        if (isWide)
        {
            ColLeft.Width = new GridLength(1.05, GridUnitType.Star);
            ColRight.Width = new GridLength(1, GridUnitType.Star);
            Grid.SetColumn(MascotPanel, 0);
            Grid.SetRow(MascotPanel, 0);
            Grid.SetColumn(FormPanel, 1);
            Grid.SetRow(FormPanel, 0);
            MobileHeader.IsVisible = false;
            PcBrandBlock.IsVisible = true;
            MascotPanel.Padding = new Thickness(20);
        }
        else
        {
            ColLeft.Width = new GridLength(1, GridUnitType.Star);
            ColRight.Width = new GridLength(0, GridUnitType.Absolute);
            Grid.SetColumn(FormPanel, 0);
            Grid.SetRow(FormPanel, 0);
            Grid.SetColumn(MascotPanel, 0);
            Grid.SetRow(MascotPanel, 1);
            MobileHeader.IsVisible = true;
            PcBrandBlock.IsVisible = false;
            MascotPanel.Padding = new Thickness(12);
        }
    }

    private async Task ShowRolePopupAsync()
    {
        RolePopupOverlay.IsVisible = true;
        RolePopupOverlay.Opacity = 0;
        RolePopupCard.Scale = 0.82;

        await Task.WhenAll(
            RolePopupOverlay.FadeTo(1, 200, Easing.CubicOut),
            RolePopupCard.ScaleTo(1.0, 280, Easing.SpringOut)
        );
    }

    private async Task HideRolePopupAsync()
    {
        await Task.WhenAll(
            RolePopupOverlay.FadeTo(0, 180, Easing.CubicIn),
            RolePopupCard.ScaleTo(0.88, 180, Easing.CubicIn)
        );
        RolePopupOverlay.IsVisible = false;
    }

    private async void OnCommuterChosen(object? sender, TappedEventArgs e)
    {
        await AnimateClickAsync(CommuterChoiceCard);
        _selectedRole = "COMMUTER";
        UpdateFormTexts();
        await HideRolePopupAsync();
        await AnimateFormEntranceAsync();
    }

    private async void OnDriverChosen(object? sender, TappedEventArgs e)
    {
        await AnimateClickAsync(DriverChoiceCard);
        _selectedRole = "DRIVER";
        UpdateFormTexts();
        await HideRolePopupAsync();
        await AnimateFormEntranceAsync();
    }

    private async void OnSwitchRoleTapped(object? sender, TappedEventArgs e)
    {
        await AnimateClickAsync(SwitchRoleButton);
        HideStatus();
        await ShowRolePopupAsync();
    }

    private async Task AnimateFormEntranceAsync()
    {
        FormPanel.Opacity = 0.4;
        FormPanel.TranslationY = 12;
        LoginBannerGroup.TranslationX = -140;
        await Task.WhenAll(
            FormPanel.FadeTo(1, 220, Easing.CubicOut),
            FormPanel.TranslateTo(0, 0, 220, Easing.CubicOut),
            LoginBannerGroup.TranslateTo(0, 0, 650, Easing.SpringOut)
        );
    }

    private void UpdateFormTexts()
    {
        bool isDriver = _selectedRole == "DRIVER";
        string roleName = isDriver ? "Driver" : "Commuter";

        FormTitleLabel.Text = _isSignUpMode ? "Sign Up" : "Login";
        FormSubtitleLabel.Text = _isSignUpMode
            ? $"Register a new {roleName} account"
            : $"Sign in to your {roleName} account";

        SubmitButtonLabel.Text = _isSignUpMode ? $"Create {roleName} Account" : $"Log In as {roleName}";
        ModePromptLabel.Text = _isSignUpMode ? "Already have an account?" : $"Don't have a {roleName.ToLower()} account?";
        ModeActionLabel.Text = _isSignUpMode ? "Log In here" : "Sign Up here";

        FullNameGroup.IsVisible = _isSignUpMode;
        VehiclePlateGroup.IsVisible = _isSignUpMode && isDriver;
    }

    private async void OnToggleModeTapped(object? sender, TappedEventArgs e)
    {
        await AnimateClickAsync(ModeActionLabel);
        _isSignUpMode = !_isSignUpMode;
        HideStatus();
        UpdateFormTexts();
        await AnimateFormEntranceAsync();
    }

    private void OnTogglePasswordTapped(object? sender, TappedEventArgs e)
    {
        PasswordEntry.IsPassword = !PasswordEntry.IsPassword;
        TogglePasswordLabel.Text = PasswordEntry.IsPassword ? "Show" : "Hide";
    }

    private async void OnSubmitTapped(object? sender, TappedEventArgs e)
    {
        if (_isBusy) return;
        await AnimateClickAsync(SubmitButton);
        HideStatus();

        string email = EmailEntry.Text?.Trim() ?? string.Empty;
        string password = PasswordEntry.Text ?? string.Empty;

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ShowStatus("Please enter your email and password.", isError: true);
            return;
        }

        if (_isSignUpMode && string.IsNullOrWhiteSpace(FullNameEntry.Text))
        {
            ShowStatus("Please enter your full name.", isError: true);
            return;
        }

        SetBusy(true);

        AuthResponse result = _isSignUpMode
            ? await _authApi.RegisterAsync(
                FullNameEntry.Text!.Trim(),
                email,
                password,
                _selectedRole,
                _selectedRole == "DRIVER" ? "JEEPNEY" : null,
                VehiclePlateEntry.Text?.Trim(),
                _selectedRole == "DRIVER" ? "Cubao–Divisoria Assoc." : null,
                _selectedRole == "DRIVER" ? "Cubao → Divisoria" : null)
            : await _authApi.LoginAsync(email, password, _selectedRole);

        SetBusy(false);

        if (!result.Success)
        {
            ShowStatus(result.Message, isError: true);
            return;
        }

        ShowStatus(result.Message, isError: false);
        await Task.Delay(350);
        await Navigation.PushAsync(new HomePage(_authApi, result));
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        LoadingSpinner.IsVisible = busy;
        LoadingSpinner.IsRunning = busy;
        SubmitButton.Opacity = busy ? 0.8 : 1.0;
    }

    private void ShowStatus(string message, bool isError)
    {
        StatusBanner.IsVisible = true;
        StatusBanner.BackgroundColor = isError ? Color.FromArgb("#FEE2E2") : Color.FromArgb("#DCFCE7");
        StatusLabel.TextColor = isError ? Color.FromArgb("#B91C1C") : Color.FromArgb("#166534");
        StatusLabel.Text = message;
    }

    private void HideStatus() => StatusBanner.IsVisible = false;

    private async void OnControlHoverEnter(object? sender, PointerEventArgs e)
    {
        if (sender is VisualElement el)
            await el.ScaleTo(1.03, 120, Easing.CubicOut);
    }

    private async void OnControlHoverExit(object? sender, PointerEventArgs e)
    {
        if (sender is VisualElement el)
            await el.ScaleTo(1.0, 120, Easing.CubicOut);
    }

    private async void OnRoleCardHoverEnter(object? sender, PointerEventArgs e)
    {
        if (sender is VisualElement el)
            await el.ScaleTo(1.025, 130, Easing.CubicOut);
    }

    private async void OnRoleCardHoverExit(object? sender, PointerEventArgs e)
    {
        if (sender is VisualElement el)
            await el.ScaleTo(1.0, 130, Easing.CubicOut);
    }

    private static async Task AnimateClickAsync(VisualElement element)
    {
        await element.ScaleTo(0.94, 70, Easing.CubicIn);
        await element.ScaleTo(1.0, 140, Easing.SpringOut);
    }
}
