using SakaynectApp.Controls;
using SakaynectApp.Services;

namespace SakaynectApp.Pages;

public record FriendRow(long Id, string Name, string Email, string Initials, string Status, Color StatusColor, Color Ring, Color Fill, string Kind, bool OnMap)
{
    public bool IsRequest => Kind == "incoming";
    public string RemoveText => Kind switch { "incoming" => "Decline", "outgoing" => "Cancel", _ => "Remove" };
}

public partial class FriendsView : ContentView
{
    private HomePage _home = null!;
    private FriendList? _list;
    private List<LiveFriend> _live = [];
    private bool _settingSwitch;

    public FriendsView() => InitializeComponent();

    public void Attach(HomePage home) => _home = home;

    public async Task LoadAsync()
    {
        ShowSharing();
        Failed.IsVisible = false;
        Loading.IsRunning = _list == null;
        try { Use(await App.Api.FriendsAsync()); }
        catch (ApiException e)
        {
            Failed.IsVisible = _list == null;
            FailedText.Text = e.Message;
        }
        Loading.IsRunning = false;
    }

    public void ShowLive(List<LiveFriend> live)
    {
        _live = live;
        if (IsVisible) Draw();
    }

    private void Use(FriendList list)
    {
        _list = list;
        Draw();
    }

    private void Draw()
    {
        if (_list == null) return;
        Color muted = Color.FromArgb("#56607D"), ink = Color.FromArgb("#0E1533"), yellow = Color.FromArgb("#FFC61A"), green = Color.FromArgb("#137A43");
        var q = SearchEntry.Text?.Trim() ?? "";

        FriendRow Row(Friend f, string kind)
        {
            var on = kind == "friend" ? _live.FirstOrDefault(l => l.Id == f.Id) : null;
            var status = kind switch
            {
                "incoming" => "Wants to be friends",
                "outgoing" => "Waiting for them to accept",
                _ => on == null ? (f.Sharing ? "Not on the road now" : "Location sharing is off")
                    : on.Plate == null ? $"{HomePage.ActivityOf(on.Activity)}, {_home.Ago(on.At)}"
                    : $"{(on.Activity == "DRIVING" ? "Driving" : "Riding")} {HomePage.NameOf(on.VehicleType!).ToLowerInvariant()} {on.Plate}, {_home.Ago(on.At)}"
            };
            return new FriendRow(f.Id, f.Name, f.Email, HomePage.InitialsOf(f.Name), status, on != null ? green : muted,
                on != null ? yellow : Colors.Transparent, on != null ? ink : Color.FromArgb("#8A94AD"), kind, on != null);
        }

        var rows = _list.Incoming.Select(f => Row(f, "incoming"))
            .Concat(_list.Friends.Select(f => Row(f, "friend")).OrderByDescending(r => r.OnMap).ThenBy(r => r.Name))
            .Concat(_list.Outgoing.Select(f => Row(f, "outgoing"))).ToList();
        SearchBox.IsVisible = rows.Count > 6;
        if (rows.Count == 0 && !Empty.IsVisible) EmptyArt.Pop(.7, 520);
        Empty.IsVisible = rows.Count == 0;
        rows = rows.Where(r => r.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase)).ToList();
        if (List.ItemsSource is not List<FriendRow> old || !old.SequenceEqual(rows)) List.ItemsSource = rows;
    }

    private void ShowSharing()
    {
        _settingSwitch = true;
        var user = App.Api.User!;
        ShareSwitch.IsToggled = user.Sharing.Friends;
        ShareNote.Text = user.IsDriver ? "Friends see you only while you're live." : "Only accepted friends, only while Komyut is open.";
        _settingSwitch = false;
    }

    private void Say(string? text, bool error = false)
    {
        Message.IsVisible = text != null;
        Message.Text = text;
        Message.TextColor = Color.FromArgb(error ? "#B3261E" : "#137A43");
    }

    private async void OnShare(object? s, ToggledEventArgs e)
    {
        if (_settingSwitch) return;
        try { await _home.SetSharingAsync(e.Value, App.Api.User!.Sharing.Drivers); Say(null); }
        catch (ApiException x) { Say(x.Message, true); }
        if (App.Api.User != null) ShowSharing();
    }

    private void OnToggleAdd(object? s, EventArgs e)
    {
        AddPanel.IsVisible = !AddPanel.IsVisible;
        Say(null);
        if (!AddPanel.IsVisible) return;
        AddPanel.Enter(0, -14, 220);
        EmailEntry.Focus();
    }

    private async void OnAdd(object? s, EventArgs e)
    {
        var email = EmailEntry.Text?.Trim() ?? "";
        if (!email.Contains('@')) { Say("Enter their email address.", true); return; }
        AddButton.IsEnabled = false;
        if (await TryAsync(() => App.Api.AddFriendAsync(email)))
        {
            var accepted = _list!.Friends.Any(f => f.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
            EmailEntry.Text = "";
            AddPanel.IsVisible = false;
            Pop.Toast(accepted ? "You're now friends!" : "Request sent");
        }
        AddButton.IsEnabled = true;
    }

    private async Task<bool> TryAsync(Func<Task<FriendList>> call)
    {
        try { Use(await call()); Say(null); return true; }
        catch (ApiException x) { Say(x.Message, true); return false; }
    }

    private async void OnAccept(object? s, EventArgs e)
    {
        var row = (FriendRow)((Button)s!).CommandParameter;
        if (await TryAsync(() => App.Api.AddFriendAsync(row.Email))) Pop.Toast($"You and {row.Name.Split(' ')[0]} are friends!");
    }

    private async void OnRemove(object? s, EventArgs e)
    {
        var row = (FriendRow)((Button)s!).CommandParameter;
        if (row.Kind == "friend" && !await Pop.AskAsync("offline", $"Remove {row.Name}?", "You'll stop seeing each other on the map.", "Remove", "Keep", danger: true)) return;
        await TryAsync(() => App.Api.RemoveFriendAsync(row.Id));
    }

    private void OnRow(object? s, TappedEventArgs e) { if (e.Parameter is FriendRow { OnMap: true } r) _home.ShowFriendOnMap(r.Id); }
    private void OnSearch(object? s, TextChangedEventArgs e) => Draw();
    private async void OnRetry(object? s, EventArgs e) => await LoadAsync();
}
