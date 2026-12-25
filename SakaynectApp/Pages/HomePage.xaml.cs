using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using SakaynectApp.Controls;
using SakaynectApp.Services;

namespace SakaynectApp.Pages;

public record SheetRow(string Key, string Art, string Title, string Route, string Distance, string Status, Color StatusColor)
{
    public bool HasRoute => Route != "";
}
public record SearchHit(string Art, string Title, string Subtitle, Func<Task> Open);

public record Place(string Name, double Lat, double Lng, string Note);

/// <summary>The map, its bottom sheet and the tabs. Commuters and drivers share the map but get different sheets.</summary>
public partial class HomePage : ContentPage
{
    private const double Peek = 118;
    private static readonly Color Live = Color.FromArgb("#137A43"), Muted = Color.FromArgb("#555B69"), Blue = Color.FromArgb("#0B2265");
    private static readonly string[] Types = ["ALL", "JEEPNEY", "TRICYCLE", "BUS"];

    private readonly ApiClient _api = App.Api;
    private readonly LiveConnection _live = new(() => App.Api.Token);
    private readonly LocationService _gps = new();
    private readonly bool _driver;

    private readonly Dictionary<string, LiveVehicle> _vehicles = [];
    private readonly ObservableCollection<SheetRow> _rows = [];
    private List<LiveFriend> _friends = [];
    private List<LiveCommuter> _commuters = [];
    private LiveSelf _me;
    private List<TransitRoute> _routes = [];
    private List<Terminal> _terminals = [];
    private List<Corridor> _traffic = [];

    private string? _selected, _following;
    private string _type = "ALL";
    private TransitRoute? _route;
    private Eta? _eta;
    private string? _rideError;
    private Place? _start;                      // where the commuter says they are; null means this device's own location
    private bool _pickingStart;
    private HashSet<string>? _group;            // plates in the crowd the user tapped
    private bool _mapReady, _gotFrame, _wantLive, _alive = true, _paused;
    private const string TrafficKey = "komyut_traffic_first";   // traffic starts on; the older key remembered it as off
    private bool _trafficOn = Preferences.Get(TrafficKey, true);
    private long _serverNow;
    private readonly Stopwatch _sinceFrame = Stopwatch.StartNew(), _sinceSent = Stopwatch.StartNew(), _disconnected = Stopwatch.StartNew();
#if WINDOWS
    private bool _mapLoaded;
    private long _mapTalked = Stopwatch.GetTimestamp();
#endif
    private IDispatcherTimer? _clock;
    private int _ticks;

    public HomePage(bool welcome = false)
    {
        InitializeComponent();
        var user = _api.User!;
        _driver = user.IsDriver;
        _me = new LiveSelf(false, null, user.Sharing.Friends, user.Sharing.Drivers);
        Initials.Text = InitialsOf(user.FullName);
        Items.ItemsSource = _rows;
        BuildTypeFilter();
        FriendsTab.Attach(this);
        ProfileTab.Attach(this);
        ShowTab(MapTab);
        UpdateTrafficButton();
        StartBox.IsVisible = !_driver;
        ShowStart();

        _live.Frame += OnFrame;
        _live.Opened += OnOpened;
        _live.Changed += () => { if (!_live.Connected) _disconnected.Restart(); Refresh(); };
        _live.Unauthorized += () => App.SignOut("Your session ended. Log in again.");
        _gps.Moved += OnMoved;
        _gps.StateChanged += Refresh;

        Map.Source = new UrlWebViewSource { Url = "komyut_map.html" };
        _clock = Dispatcher.CreateTimer();
        _clock.Interval = TimeSpan.FromSeconds(2);
        _clock.Tick += OnClock;
        _clock.Start();
        _live.Start();
        _ = StartAsync();
        if (welcome) Loaded += (_, _) => Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(900), () => _ = Pop.AskAsync(_driver ? "checking" : "success", "Sakay na, " + user.FullName.Split(' ')[0] + "!",
            _driver ? "We're checking your vehicle and terminal. You can go live as soon as you're approved." : "The colours on the map show how the roads are moving. Check them before you leave, then find your ride.", _driver ? "Got it" : "Show me the map"));
    }

    private async Task StartAsync()
    {
        await LoadCatalogAsync();
        await _gps.StartAsync(_driver);
        try { await _api.RefreshProfileAsync(); ProfileTab.Refresh(); Refresh(); }
        catch (ApiException) { /* the saved profile is good enough until the next start */ }
    }

    private async Task LoadCatalogAsync()
    {
        try
        {
            if (_routes.Count == 0) _routes = await _api.RoutesAsync();
            if (_terminals.Count == 0) _terminals = await _api.TerminalsAsync();
            if (_trafficOn) await LoadTrafficAsync();
        }
        catch (ApiException) { /* retried when the connection comes back */ }
    }

    // ---------- lifecycle ----------

    /// <summary>In the background only a driver who is live keeps running; everyone else stops using GPS and data.</summary>
    public void Pause()
    {
        if (_driver && _wantLive) return;
        _paused = true;
        _clock?.Stop();
        _live.Stop();
        _gps.Stop();
    }

    public void Resume()
    {
        if (!_alive || !_paused) return;
        _paused = false;
        _clock?.Start();
        _live.Start();
        _ = _gps.StartAsync(_driver);
    }

    /// <summary>
    /// Stops everything, then waits until the map is quiet. On Windows, MAUI crashes the app when a page load or a
    /// komyut:// message finishes after its WebView is gone, so the page may only be removed after this.
    /// </summary>
    public async Task ShutdownAsync()
    {
        _alive = false;
        _clock?.Stop();
        _live.Stop();
        _gps.Stop();
        SetForegroundService(false);
#if WINDOWS
        if (_mapLoaded) _ = Map.EvaluateJavaScriptAsync("native = false");
        for (var i = 0; i < 50 && (!_mapLoaded || Stopwatch.GetElapsedTime(_mapTalked) < TimeSpan.FromMilliseconds(500)); i++) await Task.Delay(100);
#else
        await Task.CompletedTask;
#endif
    }

    private static void SetForegroundService(bool on)
    {
#if ANDROID
        DriverLiveService.Set(on);
#endif
    }

    // ---------- live data ----------

    private void OnOpened()
    {
        _vehicles.Clear();   // the server now sends a full picture again
        Js("clearLive");
        _ = LoadCatalogAsync();
    }

    private void OnFrame(LiveFrame f, string json)
    {
        if (!_alive) return;
        _gotFrame = true;
        _serverNow = f.Now;
        _sinceFrame.Restart();
        foreach (var v in f.Vehicles ?? []) _vehicles[v.Plate] = v;
        foreach (var plate in f.Gone ?? []) _vehicles.Remove(plate);
        if (f.Commuters != null) _commuters = f.Commuters;
        if (f.Friends != null) { _friends = f.Friends; FriendsTab.ShowLive(_friends); }
        if (f.Me != null)
        {
            _me = f.Me;
            // the server is the authority on whether this driver may be live
            if (_wantLive && !f.Me.Online && _api.User is { DriverVerified: false }) SetLive(false);
        }
        if (f.Vehicles != null || f.Gone != null || f.Friends != null || f.Commuters != null) JsRaw("frame", "[" + json + "]");
        Refresh();
    }

    private long Age(long at) => _serverNow == 0 ? 0 : Math.Max(0, _serverNow + _sinceFrame.ElapsedMilliseconds - at);

    public string Ago(long at)
    {
        var s = Age(at) / 1000;
        return s < 12 ? "just now" : s < 60 ? $"{s / 5 * 5} s ago" : $"{s / 60} min ago";
    }

    private void OnMoved(Location l)
    {
        Js("me", l.Latitude, l.Longitude, l.Accuracy ?? 0);
        ShowStart();
        // positions leave the phone only while the driver is live or the commuter is sharing
        var share = _driver ? _wantLive : _me.ShareFriends || _me.ShareDrivers;
        if (share && _sinceSent.ElapsedMilliseconds >= (_driver ? 2500 : 8000))
        {
            _sinceSent.Restart();
            _live.SendLocation(l, _route?.Name);
        }
    }

    /// <summary>Distances and arrival times count from here. Sharing and boarding always use the real GPS position.</summary>
    private Location? Here => _start == null ? _gps.Last : new Location(_start.Lat, _start.Lng);

    private static bool InArea(Location l) => Meters(l, 13.947, 121.156) < 20_000;

    private void ShowStart()
    {
        var gps = _gps.Last;
        PlaceText.Text = !_driver ? "Where are you going?" : gps == null ? "Lipa City" : Nearby(gps);
        var known = _start != null || gps != null && InArea(gps);
        StartText.Text = _start != null ? "From " + _start.Name : known ? Nearby(gps!) : "Where are you?";
        StartAction.Text = known ? "Change" : "Choose a place";
    }

    private void SetStart(Place? place)
    {
        _start = place;
        _eta = null;
        Js("here", place?.Lat, place?.Lng, place?.Name);
        if (place == null) OnLocate(null, EventArgs.Empty);
        ShowStart();
        StartBox.Pop(.85);
        Refresh();
    }

    /// <summary>Every place Komyut knows: terminals and stops.</summary>
    private IEnumerable<Place> Places() => _terminals.GroupBy(t => t.AreaName).Select(g => new Place(g.Key, g.First().Lat, g.First().Lng, "Terminal"))
        .Concat(_routes.SelectMany(r => r.Stops).Select(x => new Place(x.Name, x.Lat, x.Lng, "Stop")));

    private string Nearby(Location l)
    {
        var spots = Places();
        var best = spots.Select(s => (s.Name, D: Meters(l, s.Lat, s.Lng))).OrderBy(s => s.D).FirstOrDefault();
        return best.Name != null && best.D < 1200 ? "Near " + best.Name : best.D < 20_000 ? "Lipa City" : "Lipa City (you're outside the area)";
    }

    private static double Meters(Location a, double lat, double lng) => a.CalculateDistance(lat, lng, DistanceUnits.Kilometers) * 1000;
    private static string DistanceText(double m) => m < 950 ? $"{Math.Max(10, Math.Round(m / 10) * 10)} m" : (m / 1000).ToString("0.0", CultureInfo.InvariantCulture) + " km";

    private async void OnClock(object? s, EventArgs e)
    {
        _ticks++;
        if (!_live.Connected && _vehicles.Count + _commuters.Count + _friends.Count > 0 && _disconnected.Elapsed > TimeSpan.FromMinutes(2))
        {
            _vehicles.Clear();
            _commuters = [];
            _friends = [];
            FriendsTab.ShowLive(_friends);
            Js("clearLive");
        }
        if (MapTab.IsVisible) Refresh();
        if (_driver && _ticks % 10 == 0 && _api.User is { DriverVerified: false }) await CheckApprovalAsync();
        if (_trafficOn && _ticks % 30 == 0) await LoadTrafficAsync();
        if (_selected != null && !_driver && _ticks % 7 == 0) await LoadEtaAsync();
    }

    /// <summary>A waiting driver hears about the decision without reopening the app.</summary>
    private async Task CheckApprovalAsync()
    {
        try { await _api.RefreshProfileAsync(); }
        catch (ApiException) { return; }
        Refresh();
        if (_api.User is { DriverVerified: true } && _alive)
            await Pop.AskAsync("approved", "You're approved!", "Your vehicle can go on the map now. Tap Go live when you start your trip.", "Let's go");
    }

    // ---------- map bridge ----------

    private void Js(string fn, params object?[] args) => JsRaw(fn, JsonSerializer.Serialize(args, ApiClient.Json));

    private void JsRaw(string fn, string argsJson)
    {
        if (!_mapReady || _paused) return;
        _ = Map.EvaluateJavaScriptAsync($"call('{fn}','{Convert.ToBase64String(Encoding.UTF8.GetBytes(argsJson))}')");
    }

    private void OnMapReady(object? s, WebNavigatedEventArgs e)
    {
#if WINDOWS
        _mapLoaded = true;
        _mapTalked = Stopwatch.GetTimestamp();
#endif
        if (e.Result != WebNavigationResult.Success || _mapReady) return;
        _mapReady = true;
        Js("setPad", Peek);
        if (_vehicles.Count > 0 || _friends.Count > 0 || _commuters.Count > 0)
            Js("frame", new LiveFrame(_serverNow, [.. _vehicles.Values], null, _friends, _commuters, null));
        if (_gps.Last is { } l) Js("me", l.Latitude, l.Longitude, l.Accuracy ?? 0);
        if (_start is { } from) Js("here", from.Lat, from.Lng, from.Name);
        if (_trafficOn) Js("traffic", _traffic);
        Js("start");
    }

    private void OnMapNavigating(object? s, WebNavigatingEventArgs e)
    {
#if WINDOWS
        _mapTalked = Stopwatch.GetTimestamp();
#endif
        if (!e.Url.StartsWith("komyut://", StringComparison.Ordinal))
        {
            // the map page only ever loads itself; attribution links open in the browser
            if (_mapReady && e.Url.StartsWith("http", StringComparison.Ordinal)) { e.Cancel = true; _ = Launcher.OpenAsync(e.Url); }
            return;
        }
        e.Cancel = true;
        var uri = new Uri(e.Url);
        var q = System.Web.HttpUtility.ParseQueryString(uri.Query);
        switch (uri.Host)
        {
            case "view":
                double N(string k) => double.Parse(q[k]!, CultureInfo.InvariantCulture);
                _live.SetView(N("s"), N("w"), N("n"), N("e"));
                break;
            case "select":
                if (q["key"] == "") _group = null;
                Select(q["key"], fromMap: true);
                break;
            case "group":
                _group = q["plates"]!.Split('|').ToHashSet();
                Select(null, fromMap: true);
                Snap(Half);
                break;
            case "unfollow": _following = null; Refresh(); break;
        }
    }

    // ---------- selection ----------

    public void Select(string? key, bool fromMap = false)
    {
        _selected = string.IsNullOrEmpty(key) ? null : key;
        _following = null;
        _eta = null;
        _rideError = null;
        if (!fromMap) Js("select", _selected);
        Js("followKey", (string?)null);
        var v = SelectedVehicle;
        Js("route", v != null ? _routes.FirstOrDefault(r => r.Name == v.Route) : _route);
        Refresh();
        if (_selected != null)
        {
            Snap(Half);
            DetailArt.Enter(-110, 0, 460);   // it drives in
            DetailPane.Enter(0, 22, 320);
        }
        if (v != null && !_driver) _ = LoadEtaAsync();
    }

    private LiveVehicle? SelectedVehicle => _selected?.StartsWith("v:") == true ? _vehicles.GetValueOrDefault(_selected[2..]) : null;

    private async Task LoadEtaAsync()
    {
        var plate = SelectedVehicle?.Plate;
        if (plate == null || Here is not { } here) return;
        try
        {
            var eta = await _api.EtaAsync(plate, here.Latitude, here.Longitude);
            if (SelectedVehicle?.Plate == plate) { _eta = eta; Refresh(); }
        }
        catch (ApiException) { _eta = null; }
    }

    private void OnCloseDetail(object? s, EventArgs e) => Select(null);
    private void OnRowTapped(object? s, TappedEventArgs e) => Select((string?)e.Parameter);

    private void OnFollow(object? s, EventArgs e)
    {
        _following = _following == _selected ? null : _selected;
        Js("followKey", _following);
        if (_following != null) Snap(Peek + 64);
        Refresh();
    }

    private async void OnRide(object? s, EventArgs e)
    {
        if (SelectedVehicle is not { } v) return;
        RideButton.IsEnabled = false;
        _rideError = null;
        try
        {
            if (_me.Aboard == v.Plate) { await _api.LeaveAsync(); _me = _me with { Aboard = null }; Pop.Toast("You got off. Ingat!"); }
            else if (_gps.Last is { } here) { await _api.BoardAsync(v.Plate, here.Latitude, here.Longitude); _me = _me with { Aboard = v.Plate }; Pop.Toast($"You're riding {v.Plate}"); }
            else _rideError = "Turn on location first, so we can check you're at the vehicle.";
        }
        catch (ApiException x) { _rideError = x.Message; }
        RideButton.IsEnabled = true;
        Refresh();
    }

    // ---------- drawing the sheet ----------

    private void Refresh()
    {
        if (!_alive) return;
        RefreshStatus();
        var detail = _selected != null;
        ListHeader.IsVisible = ListPane.IsVisible = !detail;
        DetailHeader.IsVisible = DetailPane.IsVisible = detail;
        if (detail) RefreshDetail();
        else if (_driver) RefreshCommuters();
        else RefreshVehicles();
    }

    private void RefreshStatus()
    {
        string? text = null;
        if (_gotFrame && !_live.Connected) text = "No connection. Positions may be out of date.";
        else if (_gps.State == LocationState.Denied) text = "Location is off for Komyut. Tap to open settings.";
        else if (_gps.State == LocationState.Unavailable) text = "Can't get this device's location. Tap to retry.";
        else if (!_driver && (_me.ShareFriends || _me.ShareDrivers))
            text = "Sharing your location with " + (_me is { ShareFriends: true, ShareDrivers: true } ? "drivers and friends" : _me.ShareFriends ? "friends" : "nearby drivers");
        StatusBar.IsVisible = text != null;
        if (StatusText.Text != text) StatusText.Text = text;
    }

    private async void OnStatusTapped(object? s, TappedEventArgs e)
    {
        if (_gps.State == LocationState.Denied) AppInfo.ShowSettingsUI();
        if (_gps.State is LocationState.Denied or LocationState.Unavailable) { _gps.Stop(); await _gps.StartAsync(_driver); }
        else if (_live.Connected) ShowTab(ProfileTab);
    }

    private void RefreshVehicles()
    {
        var here = Here;
        GroupFilter.IsVisible = _group != null;
        RouteFilter.IsVisible = _route != null && _group == null;
        var list = _vehicles.Values.Where(v => (_group == null || _group.Contains(v.Plate)) && (_type == "ALL" || v.Type == _type) && (_route == null || v.Route == _route.Name))
            .Select(v => (v, d: here == null ? double.MaxValue : Meters(here, v.Lat, v.Lng)))
            .OrderBy(x => x.d).ThenBy(x => x.v.Plate, StringComparer.Ordinal).Take(40).ToList();
        var noun = _type switch { "JEEPNEY" => "jeepney", "TRICYCLE" => "tricycle", "BUS" => "bus", _ => "vehicle" };
        var count = !_gotFrame ? "Finding vehicles" : list.Count == 0 ? "No " + Plural(noun) + " here yet"
            : list.Count == 1 ? $"1 {noun} in this area" : $"{list.Count} {Plural(noun)} " + (_group == null ? "in this area" : "in this spot");
        var nearest = here == null || !InArea(here) ? "Choose where you are to see the closest first" : _start != null ? $"Closest to {_start.Name} first" : "Closest to you first";
        var jam = Worst();
        TrafficColor.IsVisible = SecondLine.IsVisible = _trafficOn;
        (ListTitle.Text, ListSubtitle.Text) = _trafficOn ? TrafficText(jam) : (count, nearest);
        SecondLine.Text = count;
        TrafficColor.Color = PaceColor(jam);
        Sync(list.Select(x => new SheetRow("v:" + x.v.Plate, ArtOf(x.v.Type), $"{NameOf(x.v.Type)} {x.v.Plate}", x.v.Route,
            here == null ? "" : DistanceText(x.d), StatusOf(x.v), Current(x.v) && x.v.Status == "LIVE" ? Live : Muted)).ToList());
        ShowEmpty(list.Count == 0, "scene_no_vehicles.png", "No one is live in this part of the map",
            _route != null || _type != "ALL" ? "Clear the filter or zoom out to see more." : "Vehicles appear when their drivers go live. Zoom out to check a wider area.");
    }

    /// <summary>The road to warn about first: a jam on a road this person usually takes, then whatever is slowest.</summary>
    private Corridor? Worst() => _traffic.FirstOrDefault(t => t.Usual && t.Level is "HEAVY" or "SEVERE")
        ?? _traffic.Where(t => t.Level != "UNKNOWN").OrderBy(t => Array.IndexOf(["SEVERE", "HEAVY", "MODERATE", "SMOOTH"], t.Level)).FirstOrDefault();

    private static Color PaceColor(Corridor? c) => Color.FromArgb(c?.Level switch { "SMOOTH" => "#1E9E5A", "MODERATE" => "#F2C200", "HEAVY" => "#F07C12", "SEVERE" => "#D42A2A", _ => "#9AA3B8" });

    private static (string Title, string Detail) TrafficText(Corridor? c)
    {
        if (c == null) return ("No traffic reports yet", "They come from vehicles that are live");
        var pace = c.Level switch { "SMOOTH" => "Clear", "MODERATE" => "Slow", "HEAVY" => "Heavy", _ => "Jammed" };
        return ($"{pace} on {c.Name}", c.Source == "LIVE" ? (c.Kph is int kph ? $"{kph} km/h now, " : "Now, ") + $"from {c.Vehicles} live vehicles" : "Estimate for this hour");
    }

    private void RefreshCommuters()
    {
        var verified = _api.User?.DriverVerified == true;
        LiveButton.IsVisible = true;
        LiveButton.IsEnabled = verified;
        LiveButton.Text = _wantLive ? "Go offline" : "Go live";
        LiveButton.BackgroundColor = _wantLive ? Color.FromArgb("#E8EBF3") : Blue;
        LiveButton.TextColor = _wantLive ? Blue : Colors.White;
        TypeFilter.IsVisible = false;
        SecondLine.IsVisible = _trafficOn;
        SecondLine.Text = TrafficText(Worst()).Title;
        var n = _me.Online ? _commuters.Count : 0;
        var declined = _api.User?.DriverDeclined == true;
        ListTitle.Text = declined ? "Not approved" : !verified ? "Waiting for approval" : !_wantLive ? "You're offline" : !_me.Online ? "Going live" : n == 1 ? "1 commuter nearby" : $"{n} commuters nearby";
        ListSubtitle.Text = declined ? "Your vehicle can't go live" : !verified ? "We're checking your driver details" : _me.Online ? "Within 1 km. Commuters can see you." : "Go live to appear on the map";
        Sync(!_me.Online ? [] : _commuters.Select((c, i) => new SheetRow("c:" + c.Id, "komyut_commuter.png", ActivityOf(c.Activity), c.Route ?? "",
            "~" + DistanceText(Math.Max(50, c.Meters)), Ago(c.At), Muted)).ToList());
        if (declined) ShowEmpty(true, "scene_offline.png", "We couldn't confirm your details", "Ask your terminal or TODA to contact Komyut. You can still use the map.");
        else if (!verified) ShowEmpty(true, "scene_checking.png", "Your account is being checked", "You can go live as soon as you're approved.");
        else if (!_me.Online) ShowEmpty(true, "scene_no_commuters.png", "See who's waiting", "Go live to see commuters near you who share their location.");
        else ShowEmpty(n == 0, "scene_no_commuters.png", "No commuters nearby", "People who share their location show up here on their own.");
    }

    private void ShowEmpty(bool empty, string art, string title, string text)
    {
        Loading.IsRunning = Loading.IsVisible = !_gotFrame;
        Empty.IsVisible = empty && _gotFrame;
        Items.IsVisible = !Empty.IsVisible;
        if (!Empty.IsVisible) return;
        if (EmptyTitle.Text != title) { EmptyArt.Source = art; EmptyTitle.Text = title; EmptyArt.Pop(.7, 520); }
        EmptyText.Text = text;
    }

    /// <summary>Changes only the rows that differ, so the list keeps its scroll position and never flickers.</summary>
    private void Sync(List<SheetRow> next)
    {
        for (int i = 0; i < next.Count; i++)
        {
            if (i >= _rows.Count) _rows.Add(next[i]);
            else if (_rows[i] != next[i]) _rows[i] = next[i];
        }
        while (_rows.Count > next.Count) _rows.RemoveAt(_rows.Count - 1);
    }

    private void RefreshDetail()
    {
        DetailExtra.Text = "";
        if (_selected!.StartsWith("f:"))
        {
            var f = _friends.FirstOrDefault(x => "f:" + x.Id == _selected);
            if (f == null) { Select(null); return; }
            DetailTitle.Text = f.Name;
            DetailArt.Source = f.VehicleType == null ? "komyut_commuter.png" : ArtOf(f.VehicleType);
            DetailRoute.IsVisible = false;
            EtaValue.Text = Here is { } here ? DistanceText(Meters(here, f.Lat, f.Lng)) + " away" : "On the map";
            EtaNote.Text = "Updated " + Ago(f.At);
            StateValue.Text = f.Plate != null ? (f.Activity == "DRIVING" ? "Driving" : "Riding") : ActivityOf(f.Activity);
            StateNote.Text = f.Plate ?? "";
            DetailActions.IsVisible = true;
            RideButton.IsVisible = false;
        }
        else if (_selected.StartsWith("c:"))
        {
            var c = _commuters.FirstOrDefault(x => "c:" + x.Id == _selected);
            if (c == null) { Select(null); return; }
            DetailTitle.Text = "Commuter";
            DetailArt.Source = "komyut_commuter.png";
            DetailRoute.IsVisible = c.Route != null;
            DetailRoute.Route = c.Route ?? "";
            EtaValue.Text = "~" + DistanceText(Math.Max(50, c.Meters));
            EtaNote.Text = "Approximate distance";
            StateValue.Text = ActivityOf(c.Activity);
            StateNote.Text = "Updated " + Ago(c.At);
            DetailActions.IsVisible = false;
            DetailExtra.Text = "To protect commuters, you see an approximate spot and no name.";
        }
        else
        {
            var v = SelectedVehicle;
            if (v == null) { Select(null); return; }
            DetailTitle.Text = $"{NameOf(v.Type)} {v.Plate}";
            DetailArt.Source = ArtOf(v.Type);
            DetailRoute.IsVisible = true;
            DetailRoute.Route = v.Route;
            var here = Here;
            var live = Current(v) && v.Status == "LIVE";
            if (live && _eta is { Available: true })
            {
                EtaValue.Text = $"{_eta.MinMinutes}–{_eta.MaxMinutes} min";
                EtaNote.Text = _eta.Basis == "LIVE_TRAFFIC" ? "Until it passes near you, with live traffic" : "Until it passes near you";
            }
            else
            {
                EtaValue.Text = here == null ? "No estimate" : DistanceText(Meters(here, v.Lat, v.Lng)) + " away";
                EtaNote.Text = here == null ? "Choose where you are to see arrival time" : _eta?.Reason ?? "";
            }
            StateValue.Text = live ? (v.Kph >= 3 ? $"{v.Kph} km/h" : "Stopped") : Current(v) ? "Parked" : "Signal lost";
            StateNote.Text = live && v.Heading is { } h && v.Kph >= 3 ? $"Heading {Compass(h)}, {Ago(v.At)}" : "Updated " + Ago(v.At);
            DetailActions.IsVisible = true;
            RideButton.IsVisible = !_driver;
            RideButton.Text = _me.Aboard == v.Plate ? "I got off" : "I'm riding this";
            DetailExtra.Text = _rideError ?? (_me.Aboard == v.Plate && _me.ShareFriends ? "Friends you share with can see you're on this vehicle." : $"Seats {v.Capacity}");
        }
        FollowButton.Text = _following == _selected ? "Stop following" : "Follow on map";
        Grid.SetColumnSpan(FollowButton, RideButton.IsVisible ? 1 : 2);
    }

    public static string NameOf(string type) => type switch { "BUS" => "Bus", "TRICYCLE" => "Tricycle", _ => "Jeepney" };
    public static string ArtOf(string type) => type switch { "BUS" => "vehicle_bus.png", "TRICYCLE" => "vehicle_tricycle.png", _ => "vehicle_jeepney.png" };
    public static string ActivityOf(string a) => a switch { "WALKING" => "Walking", "RIDING" => "On the move", "DRIVING" => "Driving", _ => "Standing by" };
    public static string InitialsOf(string name) => string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));
    private static string Plural(string n) => n == "bus" ? "buses" : n + "s";
    /// <summary>The server's word is only good while we are connected and the fix is recent.</summary>
    private bool Current(LiveVehicle v) => v.Status != "DELAYED" && _live.Connected && Age(v.At) < 40_000;
    private string StatusOf(LiveVehicle v) => !Current(v) ? "Seen " + Ago(v.At) : v.Status == "PARKED" ? "Parked" : "Live";
    private static string Compass(double h) => new[] { "north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest" }[(int)Math.Round(h / 45) % 8];

    // ---------- filters and search ----------

    private void BuildTypeFilter()
    {
        for (int i = 0; i < Types.Length; i++)
        {
            var type = Types[i];
            var b = new Button { Text = type == "ALL" ? "All" : type == "BUS" ? "Buses" : NameOf(type) + "s", Style = (Style)Application.Current!.Resources["Secondary"], FontSize = 14, HeightRequest = 38, CornerRadius = 19, Padding = 0 };
            b.Clicked += (_, _) => SetType(type);
            TypeFilter.Add(b, i);
        }
        SetType("ALL");
    }

    private void SetType(string type)
    {
        _type = type;
        foreach (var (b, i) in TypeFilter.Children.OfType<Button>().Select((b, i) => (b, i)))
        {
            var on = Types[i] == type;
            b.BackgroundColor = on ? Blue : Color.FromArgb("#F3F5FA");
            b.TextColor = on ? Colors.White : Color.FromArgb("#0A0A0A");
        }
        ApplyFilter();
    }

    private void OnClearGroup(object? s, EventArgs e) { _group = null; Refresh(); }

    private void SetRoute(TransitRoute? route)
    {
        _route = route;
        _group = null;
        RouteFilterSign.Route = route?.Name ?? "";
        Js("route", route, true);
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        Js("setFilter", _type, _route?.Name);
        Refresh();
    }

    private void OnClearRoute(object? s, EventArgs e) => SetRoute(null);

    private void OnOpenSearch(object? s, TappedEventArgs e) => _ = OpenSearchAsync(pickingStart: false);
    private void OnPickStart(object? s, TappedEventArgs e) => _ = OpenSearchAsync(pickingStart: true);

    private async Task OpenSearchAsync(bool pickingStart)
    {
        _pickingStart = pickingStart;
        SearchEntry.Placeholder = pickingStart ? "Where are you now?" : "Place, route or plate";
        SearchPanel.IsVisible = true;
        SearchPanel.Enter(0, 40, 220);
        SearchEntry.Text = "";
        ShowHits("");
        SearchEntry.Focus();
        await LoadCatalogAsync();
        ShowHits(SearchEntry.Text ?? "");
    }

    private void OnCloseSearch(object? s, EventArgs e) => CloseSearch();
    private void CloseSearch() { SearchEntry.Unfocus(); SearchPanel.IsVisible = false; }
    private void OnSearchChanged(object? s, TextChangedEventArgs e) => ShowHits(e.NewTextValue ?? "");

    private void ShowHits(string query)
    {
        var hits = new List<SearchHit>();
        var picking = _pickingStart;
        if (picking)
        {
            var gps = _gps.Last;
            hits.Add(new SearchHit("ic_locate.png", "Use my current location", gps == null ? "Needs location turned on" : Nearby(gps), () => { SetStart(null); return Task.CompletedTask; }));
        }
        else foreach (var r in _routes)
        {
            var types = _terminals.Where(t => t.RouteName == r.Name).Select(t => t.VehicleType).Distinct().ToList();
            var type = types.FirstOrDefault() ?? "JEEPNEY";
            hits.Add(new SearchHit(ArtOf(type), RouteSign.Display(r.Name), (types.Count > 1 ? string.Join(" and ", types.Select((t, i) => i == 0 ? NameOf(t) : NameOf(t).ToLowerInvariant())) : NameOf(type)) + " route", () => { SetRoute(r); return Task.CompletedTask; }));
        }
        foreach (var place in Places())
            hits.Add(new SearchHit("ic_pin.png", place.Name, place.Note, () => { if (picking) SetStart(place); else Js("goTo", place.Lat, place.Lng, 16); return Task.CompletedTask; }));
        if (!picking)
        foreach (var v in _vehicles.Values)
            hits.Add(new SearchHit(ArtOf(v.Type), $"{NameOf(v.Type)} {v.Plate}", StatusOf(v) + " on " + RouteSign.Display(v.Route), () => { Select("v:" + v.Plate); return Task.CompletedTask; }));
        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Results.ItemsSource = hits.Where(h => words.All(w => (h.Title + " " + h.Subtitle).Contains(w, StringComparison.OrdinalIgnoreCase))).Take(30).ToList();
    }

    private async void OnHitTapped(object? s, TappedEventArgs e)
    {
        CloseSearch();
        await ((SearchHit)e.Parameter!).Open();
    }

    // ---------- map buttons ----------

    private void OnZoomIn(object? s, EventArgs e) => Js("zoom", 1);
    private void OnZoomOut(object? s, EventArgs e) => Js("zoom", -1);

    private async void OnLocate(object? s, EventArgs e)
    {
        if (_gps.State != LocationState.On) await _gps.StartAsync(_driver);
        _following = null;
        Js("locate");
    }

    private void OnTraffic(object? s, EventArgs e) => SetTraffic(!_trafficOn);
    public bool TrafficOn => _trafficOn;

    public async void SetTraffic(bool on)
    {
        if (_trafficOn == on) return;
        _trafficOn = on;
        Preferences.Set(TrafficKey, on);
        UpdateTrafficButton();
        if (on) await LoadTrafficAsync();
        else Js("traffic", new object?[] { null });
        Refresh();
    }

    private void UpdateTrafficButton()
    {
        TrafficButton.Source = _trafficOn ? "ic_traffic_on.png" : "ic_traffic.png";
        TrafficBox.BackgroundColor = _trafficOn ? Color.FromArgb("#E8EBF3") : Colors.White;
        SemanticProperties.SetDescription(TrafficButton, _trafficOn ? "Hide traffic" : "Show traffic");
    }

    private async Task LoadTrafficAsync()
    {
        try
        {
            _traffic = await _api.TrafficAsync();
            if (_trafficOn) Js("traffic", _traffic);
            Refresh();
        }
        catch (ApiException) { /* the last known layer stays; it is refreshed every minute */ }
    }

    // ---------- driver ----------

    private async void OnToggleLive(object? s, EventArgs e)
    {
        if (_wantLive) { SetLive(false); Pop.Toast("You're off the map. Pahinga muna!"); return; }
        if (_gps.State != LocationState.On) await _gps.StartAsync(true);
        if (_gps.State != LocationState.On)
        {
            if (await Pop.AskAsync("location", "Where are you?", "Komyut shows commuters where you really are, so it needs this phone's location before you go live.", "Open settings", "Not now"))
                AppInfo.ShowSettingsUI();
            return;
        }
        if (OperatingSystem.IsAndroidVersionAtLeast(33)) await Permissions.RequestAsync<Permissions.PostNotifications>();
        SetLive(true);
        Pop.Toast("You're live. Byahe na!");
    }

    private void SetLive(bool on)
    {
        _wantLive = on;
        if (!on) _commuters = [];
        _live.SetOnline(on);
        SetForegroundService(on);
        if (on && _gps.Last is { } l && DateTimeOffset.UtcNow - l.Timestamp < TimeSpan.FromSeconds(15)) _live.SendLocation(l, null);
        Refresh();
    }

    // ---------- sheet movement ----------

    private bool _entered;
    private double _shown = Peek, _panStart;
    private double Full => MapTab.Height * 0.86;
    private double Half => Math.Clamp(MapTab.Height * 0.46, 300, 420);

    private void OnMapSize(object? s, EventArgs e)
    {
        if (MapTab.Height <= 0) return;
        Sheet.HeightRequest = Full;
        if (!_entered)
        {
            _entered = true;
            Place(0);
            Snap(Peek, 420);
            return;
        }
        Place(Math.Min(_shown, Full));
        Settle();
    }

    private void Place(double shown)
    {
        _shown = shown;
        Sheet.TranslationY = Full - shown;
        MapButtons.TranslationY = -Math.Min(shown, Half) - 12;
        ZoomButtons.IsVisible = MapTab.Height - Math.Min(shown, Half) > 300;   // on short screens the search bar needs the room
    }

    private void Settle()
    {
        SheetBody.Padding = new Thickness(0, 0, 0, Math.Max(0, Full - _shown));   // keeps the last row reachable when half open
        Js("setPad", Math.Min(_shown, Half));
    }

    private void Snap(double target, uint ms = 260)
    {
        this.AbortAnimation("sheet");
        new Animation(Place, _shown, Math.Min(target, Full), Easing.CubicOut).Commit(this, "sheet", length: ms, finished: (_, _) => Settle());
    }

    private void OnSheetPan(object? s, PanUpdatedEventArgs e)
    {
        switch (e.StatusType)
        {
            case GestureStatus.Started:
                this.AbortAnimation("sheet");
                SheetBody.Padding = 0;
                _panStart = _shown;
                break;
            case GestureStatus.Running:
                // on Android the total is measured against the sheet itself, which has already moved
                var from = DeviceInfo.Platform == DevicePlatform.Android ? _shown : _panStart;
                Place(Math.Clamp(from - e.TotalY, Peek, Full));
                break;
            default:
                double[] stops = [Peek, Half, Full];
                var moved = _shown - _panStart;
                Snap(Math.Abs(moved) < 24 ? stops.MinBy(x => Math.Abs(x - _panStart))
                    : moved > 0 ? stops.FirstOrDefault(x => x > _shown - 40, Full) : stops.LastOrDefault(x => x < _shown + 40, Peek));
                break;
        }
    }

    private void OnSheetTap(object? s, TappedEventArgs e) => Snap(_shown < Half - 20 ? Half : Peek);

    // ---------- tabs ----------

    private void OnTabMap(object? s, TappedEventArgs e) => ShowTab(MapTab);
    private void OnTabFriends(object? s, TappedEventArgs e) => ShowTab(FriendsTab);
    private void OnTabProfile(object? s, TappedEventArgs e) => ShowTab(ProfileTab);
    public void OpenFriends() => ShowTab(FriendsTab);

    private void ShowTab(View tab)
    {
        MapTab.IsVisible = tab == MapTab;
        FriendsTab.IsVisible = tab == FriendsTab;
        ProfileTab.IsVisible = tab == ProfileTab;
        Nav(NavMapIcon, NavMapText, "ic_map", MapTab.IsVisible);
        Nav(NavFriendsIcon, NavFriendsText, "ic_friends", FriendsTab.IsVisible);
        Nav(NavProfileIcon, NavProfileText, "ic_profile", ProfileTab.IsVisible);
        if (tab != MapTab) tab.Enter(0, 18, 220);
        if (tab == FriendsTab) _ = FriendsTab.LoadAsync();
        if (tab == ProfileTab) ProfileTab.Opened();
    }

    private static void Nav(Image icon, Label text, string name, bool on)
    {
        if (on && text.FontFamily == "Medium") icon.Pop(.55, 420);
        icon.Source = name + (on ? "_on.png" : ".png");
        text.TextColor = on ? Blue : Muted;
        text.FontFamily = on ? "SemiBold" : "Medium";
    }

    public void ShowFriendOnMap(long id)
    {
        ShowTab(MapTab);
        Select("f:" + id);
    }

    /// <summary>Changes who can see this commuter. Throws ApiException when the server could not save it.</summary>
    public async Task SetSharingAsync(bool friends, bool drivers)
    {
        await _api.SetSharingAsync(friends, drivers);
        _me = _me with { ShareFriends = friends, ShareDrivers = drivers };
        if ((friends || drivers) && _gps.State != LocationState.On) await _gps.StartAsync(_driver);
        if ((friends || drivers) && !_driver && _gps.Last is { } l && DateTimeOffset.UtcNow - l.Timestamp < TimeSpan.FromSeconds(30)) _live.SendLocation(l, _route?.Name);
        Refresh();
    }

    protected override bool OnBackButtonPressed()
    {
        if (Pop.TryClose()) return true;
        if (SearchPanel.IsVisible) { CloseSearch(); return true; }
        if (!MapTab.IsVisible) { ShowTab(MapTab); return true; }
        if (_selected != null) { Select(null); return true; }
        return base.OnBackButtonPressed();
    }
}
