using SakaynectApp.Controls;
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
        NameText.Text = u.FullName;
        EmailText.Text = u.Email;
        RoleText.Text = u.IsDriver ? "Driver" : "Commuter";
        Mascot.Role = u.IsDriver ? "driver" : "commuter";
        VehicleBox.IsVisible = u.IsDriver;
        if (u.IsDriver)
        {
            VehicleArt.Source = HomePage.ArtOf(u.VehicleType ?? "");
            VehicleText.Text = $"{HomePage.NameOf(u.VehicleType ?? "")} {u.VehiclePlate}, {u.Terminal}";
            VehicleRoute.Route = u.Route ?? "";
            VerifiedText.Text = u.DriverVerified ? "Approved driver" : u.DriverDeclined ? "Not approved" : "Waiting for approval";
        }
        DriversRow.IsVisible = !u.IsDriver;
        DriversSwitch.IsToggled = u.Sharing.Drivers;
        FriendsSwitch.IsToggled = u.Sharing.Friends;
        SharingNote.Text = u.IsDriver ? "Your vehicle is on the map only while you're live." : "Sharing pauses whenever Komyut is closed or in the background.";
        TrafficSwitch.IsToggled = _home.TrafficOn;
        RequestsRow.IsVisible = u.Admin;
        _setting = false;
    }

    /// <summary>Called when the tab opens.</summary>
    public async void Opened()
    {
        Refresh();
        _ = Mascot.WaveAsync();
        if (App.Api.User is { Admin: true }) await CountRequestsAsync();
    }

    private async Task CountRequestsAsync()
    {
        try
        {
            var n = (await App.Api.DriversAsync()).Count(d => d.Status == "WAITING");
            RequestsText.Text = n == 0 ? "No one is waiting" : n == 1 ? "1 driver is waiting" : $"{n} drivers are waiting";
            RequestsCount.Text = n.ToString();
            RequestsBadge.IsVisible = n > 0;
            if (n > 0) RequestsBadge.Pop(.3);
        }
        catch (ApiException) { /* the row still opens the list, which explains problems */ }
    }

    private async void OnRequests(object? s, TappedEventArgs e)
    {
        var page = new DriversPage();
        page.Disappearing += async (_, _) => { if (App.Api.User != null) await CountRequestsAsync(); };
        await _home.Navigation.PushModalAsync(page);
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
        if (!await Pop.AskAsync(App.Api.User?.IsDriver == true ? "goodbye_driver" : "goodbye", "Leaving already?", "You'll need your email and password to get back in.", "Log out", "Stay", danger: true)) return;
        LogoutButton.IsEnabled = false;
        await _home.ShutdownAsync();
        await App.Api.LogoutAsync();
        App.SignOut();
    }
}
