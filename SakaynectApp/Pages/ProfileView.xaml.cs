using SakaynectApp.Services;

namespace SakaynectApp.Pages;

public partial class ProfileView : ContentView
{
    private HomePage _home = null!;
    private bool _setting;

    public ProfileView() => InitializeComponent();

    public void Attach(HomePage home) => _home = home;

    public void Refresh()
    {
        if (App.Api.User is not { } u) return;
        _setting = true;
        Initials.Text = HomePage.InitialsOf(u.FullName);
        NameText.Text = u.FullName;
        EmailText.Text = u.Email;
        RoleText.Text = u.IsDriver ? "Driver" : "Commuter";
        VehicleBox.IsVisible = u.IsDriver;
        if (u.IsDriver)
        {
            VehicleArt.Source = HomePage.ArtOf(u.VehicleType ?? "");
            VehicleText.Text = $"{HomePage.NameOf(u.VehicleType ?? "")} {u.VehiclePlate}, {u.Terminal}";
            VehicleRoute.Route = u.Route ?? "";
            VerifiedText.Text = u.DriverVerified ? "Approved driver" : "Waiting for approval";
        }
        DriversRow.IsVisible = !u.IsDriver;
        DriversSwitch.IsToggled = u.Sharing.Drivers;
        FriendsSwitch.IsToggled = u.Sharing.Friends;
        SharingNote.Text = u.IsDriver ? "Your vehicle is on the map only while you're live." : "Sharing pauses whenever Komyut is closed or in the background.";
        TrafficSwitch.IsToggled = _home.TrafficOn;
        _setting = false;
    }

    private async void OnSharing(object? s, ToggledEventArgs e)
    {
        if (_setting) return;
        Error.IsVisible = false;
        try { await _home.SetSharingAsync(FriendsSwitch.IsToggled, DriversSwitch.IsToggled); }
        catch (ApiException x)
        {
            Error.Text = x.Message;
            Error.IsVisible = true;
        }
        Refresh();   // shows what the server actually saved
    }

    private void OnTrafficToggled(object? s, ToggledEventArgs e) { if (!_setting) _home.SetTraffic(e.Value); }
    private void OnFriends(object? s, EventArgs e) => _home.OpenFriends();

    private async void OnLogout(object? s, EventArgs e)
    {
        LogoutButton.IsEnabled = false;
        _home.Shutdown();
        await App.Api.LogoutAsync();
        App.SignOut();
    }
}
