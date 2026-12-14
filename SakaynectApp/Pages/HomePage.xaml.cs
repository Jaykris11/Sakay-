using System.Text.Json;
using SakaynectApp.Services;

namespace SakaynectApp.Pages;

public record FriendDisplayItem(string FriendName, string StatusText, string RidingVehiclePlate);

public partial class HomePage : ContentPage
{
    private readonly AuthApiService _api;
    private readonly AuthResponse _user;
    private bool _isDriver;
    private bool _isPolling;
    private string _activeVehicleType = "ALL";
    private string _activeRoute = "ALL";
    private TransitStateResponse? _latestState;
    private string? _selectedKind;
    private long _selectedId;

    private static readonly Dictionary<string, (double Lat, double Lng)> AreaCoords = new()
    {
        ["Cubao, Quezon City"] = (14.6208, 121.0532),
        ["España, Manila"] = (14.6095, 120.9896),
        ["EDSA Shaw Blvd"] = (14.5812, 121.0545)
    };

    public HomePage(AuthApiService api, AuthResponse user)
    {
        InitializeComponent();
        _api = api;
        _user = user;
        _isDriver = string.Equals(user.Role, "DRIVER", StringComparison.OrdinalIgnoreCase);

        CommuterTopBar.IsVisible = !_isDriver;
        DriverTopBar.IsVisible = _isDriver;

        ProfileNameLabel.Text = user.FullName ?? "User";
        ProfileEmailLabel.Text = user.Email ?? "";
        ProfileRoleLabel.Text = _isDriver
            ? $"{user.TodaName ?? "TODA"} • {user.LockedRoute ?? ""}"
            : "Commuter Account";

        if (_isDriver)
        {
            DriverTodaLabel.Text = $"{user.TodaName ?? "TODA"} • {user.LockedRoute ?? ""}";
            FriendsHeaderTitle.Text = "Fellow Driver Friends";
        }

        AreaPicker.ItemsSource = AreaCoords.Keys.ToList();
        AreaPicker.SelectedIndex = 0;

        RoutePicker.ItemsSource = new List<string>
        {
            "ALL",
            "Cubao Gateway → Aurora Market",
            "España Blvd → Quiapo Plaza",
            "Cubao → Divisoria",
            "EDSA Shaw → Pasig Palengke",
            "EDSA Carousel"
        };
        RoutePicker.SelectedIndex = 0;

        LoadOpenStreetMap();
    }

    private async void LoadOpenStreetMap()
    {
        using var stream = await FileSystem.OpenAppPackageFileAsync("sakay_map.html");
        using var reader = new StreamReader(stream);
        var html = await reader.ReadToEndAsync();
        MapWebView.Source = new HtmlWebViewSource { Html = html };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _isPolling = true;
        if (!_isDriver)
        {
            TripSetupOverlay.IsVisible = true;
        }
        StartLivePolling();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _isPolling = false;
    }

    private void StartLivePolling()
    {
        _ = Task.Run(async () =>
        {
            while (_isPolling)
            {
                var state = await _api.GetLiveStateAsync(_user.Email ?? "");
                if (state != null)
                {
                    _latestState = state;
                    await MainThread.InvokeOnMainThreadAsync(() => PushStateToMap(state));
                }
                await Task.Delay(2500);
            }
        });
    }

    private async void PushStateToMap(TransitStateResponse state)
    {
        var pins = new List<object>();

        if (_isDriver)
        {
            string lockedRoute = _user.LockedRoute ?? "Cubao → Divisoria";
            foreach (var s in state.Stops.Where(s => s.RouteName == lockedRoute))
            {
                pins.Add(new
                {
                    kind = "STOP",
                    id = s.Id,
                    lat = s.Lat,
                    lng = s.Lng,
                    emoji = "🙋",
                    topText = $"{s.WaitingCount} waiting",
                    labelColor = "#0F2954",
                    borderColor = "#0F2954"
                });
            }

            foreach (var v in state.Vehicles.Where(v => !string.Equals(v.Plate, _user.VehiclePlate, StringComparison.OrdinalIgnoreCase)))
            {
                pins.Add(new
                {
                    kind = "VEHICLE",
                    id = v.Id,
                    lat = v.Lat,
                    lng = v.Lng,
                    emoji = GetEmoji(v.VehicleType),
                    topText = v.Label,
                    labelColor = "#2563EB",
                    borderColor = "#0F2954"
                });
            }

            var myVehicle = state.Vehicles.FirstOrDefault(v => string.Equals(v.Plate, _user.VehiclePlate, StringComparison.OrdinalIgnoreCase));
            if (myVehicle != null)
            {
                DriverSeatsLabel.Text = myVehicle.Passengers >= myVehicle.Capacity
                    ? $"{myVehicle.Capacity}/{myVehicle.Capacity} FULL"
                    : $"{myVehicle.Passengers}/{myVehicle.Capacity} Seats";
                DriverDirectionLabel.Text = myVehicle.DirectionText;
            }

            double[][]? polyline = state.RouteWaypoints.TryGetValue(lockedRoute, out var pts) ? pts : null;
            var payloadJson = JsonSerializer.Serialize(new { pins, lockedPolyline = polyline });
            await MapWebView.EvaluateJavaScriptAsync($"renderLiveState({payloadJson})");
        }
        else
        {
            foreach (var t in state.Todas.Where(t =>
                (_activeRoute == "ALL" || t.RouteName == _activeRoute) &&
                (_activeVehicleType == "ALL" || t.VehicleType == _activeVehicleType)))
            {
                pins.Add(new
                {
                    kind = "TODA",
                    id = t.Id,
                    lat = t.Lat,
                    lng = t.Lng,
                    emoji = GetEmoji(t.VehicleType),
                    topText = $"TODA • {t.ParkedInside}/{t.Capacity}",
                    labelColor = "#0F2954",
                    borderColor = "#0F2954"
                });
            }

            foreach (var v in state.Vehicles.Where(v =>
                (_activeRoute == "ALL" || v.RouteName == _activeRoute) &&
                (_activeVehicleType == "ALL" || v.VehicleType == _activeVehicleType)))
            {
                bool full = v.Passengers >= v.Capacity;
                pins.Add(new
                {
                    kind = "VEHICLE",
                    id = v.Id,
                    lat = v.Lat,
                    lng = v.Lng,
                    emoji = GetEmoji(v.VehicleType),
                    topText = full ? "FULL" : $"{v.Passengers}/{v.Capacity}",
                    labelColor = full ? "#DC2626" : "#0F2954",
                    borderColor = "#2563EB"
                });
            }

            var payloadJson = JsonSerializer.Serialize(new { pins });
            await MapWebView.EvaluateJavaScriptAsync($"renderLiveState({payloadJson})");
        }

        FriendsCollection.ItemsSource = state.Friends.Select(f =>
            new FriendDisplayItem(
                f.FriendName,
                string.IsNullOrWhiteSpace(f.RidingVehiclePlate) ? "Offline" : $"Riding / Driving {f.RidingVehiclePlate}",
                f.RidingVehiclePlate ?? "")
        ).ToList();

        UpdateSelectedCard();
    }

    private void OnMapWebViewNavigating(object? sender, WebNavigatingEventArgs e)
    {
        if (!e.Url.StartsWith("sakay://select", StringComparison.OrdinalIgnoreCase)) return;
        e.Cancel = true;

        var uri = new Uri(e.Url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        _selectedKind = query["kind"];
        if (long.TryParse(query["id"], out long id))
        {
            _selectedId = id;
            UpdateSelectedCard();
        }
    }

    private void UpdateSelectedCard()
    {
        if (_latestState == null || string.IsNullOrEmpty(_selectedKind))
        {
            SelectedDetailCard.IsVisible = false;
            return;
        }

        if (_selectedKind == "TODA")
        {
            var t = _latestState.Todas.FirstOrDefault(x => x.Id == _selectedId);
            if (t == null) return;
            SelectedDetailCard.IsVisible = true;
            DetailTitleLabel.Text = t.Name;
            DetailSubtitleLabel.Text = $"Route: {t.RouteName}";
            DetailRightBadge.Text = $"{t.QueueLeft} left in queue";
            DetailBottomLeft.Text = $"Waiting Inside: {t.ParkedInside}/{t.Capacity}";
            DetailBottomRight.Text = $"Leaves in {Math.Max(1, t.EtdSeconds / 60)} min";
        }
        else if (_selectedKind == "STOP")
        {
            var s = _latestState.Stops.FirstOrDefault(x => x.Id == _selectedId);
            if (s == null) return;
            SelectedDetailCard.IsVisible = true;
            DetailTitleLabel.Text = s.Name;
            DetailSubtitleLabel.Text = $"Route: {s.RouteName}";
            DetailRightBadge.Text = $"{s.WaitingCount} waiting";
            DetailBottomLeft.Text = "Active pickup stop";
            DetailBottomRight.Text = "";
        }
        else if (_selectedKind == "VEHICLE")
        {
            var v = _latestState.Vehicles.FirstOrDefault(x => x.Id == _selectedId);
            if (v == null) return;
            bool full = v.Passengers >= v.Capacity;
            var friend = _latestState.Friends.FirstOrDefault(f => string.Equals(f.RidingVehiclePlate, v.Plate, StringComparison.OrdinalIgnoreCase));
            SelectedDetailCard.IsVisible = true;
            DetailTitleLabel.Text = $"{v.Label} • {v.Plate}";
            DetailSubtitleLabel.Text = $"Route: {v.RouteName}";
            DetailRightBadge.Text = full ? "FULL" : $"{v.Capacity - v.Passengers} seats left";
            DetailRightBadge.TextColor = full ? Color.FromArgb("#DC2626") : Color.FromArgb("#047857");
            DetailBottomLeft.Text = $"Occupancy: {v.Passengers}/{v.Capacity}";
            DetailBottomRight.Text = friend != null ? $"👋 {friend.FriendName} aboard" : "";
        }
    }

    private async void OnToggleDriverSeatsTapped(object? sender, TappedEventArgs e)
    {
        if (_latestState == null || string.IsNullOrWhiteSpace(_user.VehiclePlate)) return;
        var v = _latestState.Vehicles.FirstOrDefault(x => string.Equals(x.Plate, _user.VehiclePlate, StringComparison.OrdinalIgnoreCase));
        if (v == null) return;
        int next = v.Passengers >= v.Capacity ? Math.Max(0, v.Capacity - 2) : v.Passengers + 1;
        await _api.UpdateDriverOccupancyAsync(v.Plate, next);
    }

    private void OnOpenSetupTapped(object? sender, TappedEventArgs e) => TripSetupOverlay.IsVisible = true;
    private void OnCloseSetupTapped(object? sender, TappedEventArgs e) => TripSetupOverlay.IsVisible = false;

    private void OnFilterAllVehicles(object? sender, TappedEventArgs e) => ApplyCommuterFilter("ALL");
    private void OnFilterJeepney(object? sender, TappedEventArgs e) => ApplyCommuterFilter("JEEPNEY");
    private void OnFilterTricycle(object? sender, TappedEventArgs e) => ApplyCommuterFilter("TRICYCLE");
    private void OnFilterBus(object? sender, TappedEventArgs e) => ApplyCommuterFilter("BUS");

    private async void ApplyCommuterFilter(string vehicleType)
    {
        _activeVehicleType = vehicleType;
        _activeRoute = RoutePicker.SelectedItem?.ToString() ?? "ALL";
        string area = AreaPicker.SelectedItem?.ToString() ?? "Cubao, Quezon City";

        CommuterLocationLabel.Text = area;
        CommuterFilterLabel.Text = $"{vehicleType} • {(_activeRoute == "ALL" ? "All Routes" : _activeRoute)}";
        TripSetupOverlay.IsVisible = false;

        if (AreaCoords.TryGetValue(area, out var coords))
        {
            await MapWebView.EvaluateJavaScriptAsync($"setUserLocation({coords.Lat}, {coords.Lng})");
        }

        if (_latestState != null) PushStateToMap(_latestState);
    }

    private async void OnZoomInTapped(object? sender, TappedEventArgs e) => await MapWebView.EvaluateJavaScriptAsync("zoomBy(1)");
    private async void OnZoomOutTapped(object? sender, TappedEventArgs e) => await MapWebView.EvaluateJavaScriptAsync("zoomBy(-1)");
    private async void OnRecenterTapped(object? sender, TappedEventArgs e)
    {
        string area = CommuterLocationLabel.Text;
        if (AreaCoords.TryGetValue(area, out var coords))
            await MapWebView.EvaluateJavaScriptAsync($"setUserLocation({coords.Lat}, {coords.Lng})");
        else
            await MapWebView.EvaluateJavaScriptAsync("setUserLocation(14.6140, 121.0350)");
    }

    private void OnNavMapTapped(object? sender, TappedEventArgs e) => SwitchBottomTab("MAP");
    private void OnNavFriendsTapped(object? sender, TappedEventArgs e) => SwitchBottomTab("FRIENDS");
    private void OnNavProfileTapped(object? sender, TappedEventArgs e) => SwitchBottomTab("PROFILE");

    private void SwitchBottomTab(string tab)
    {
        FriendsView.IsVisible = tab == "FRIENDS";
        ProfileView.IsVisible = tab == "PROFILE";
        UpdateNavCircle(NavMapBtn, tab == "MAP");
        UpdateNavCircle(NavFriendsBtn, tab == "FRIENDS");
        UpdateNavCircle(NavProfileBtn, tab == "PROFILE");
    }

    private static void UpdateNavCircle(Border btn, bool active)
    {
        btn.BackgroundColor = active ? Color.FromArgb("#0F2954") : Colors.White;
        btn.Stroke = active ? Color.FromArgb("#0F2954") : Color.FromArgb("#E2E8F0");
    }

    private async void OnAddFriendTapped(object? sender, TappedEventArgs e)
    {
        string? name = await DisplayPromptAsync("Add Friend", "Enter friend's name:");
        if (string.IsNullOrWhiteSpace(name)) return;
        await _api.AddFriendAsync(_user.Email ?? "", name, _isDriver ? "DRIVER" : "COMMUTER");
    }

    private async void OnLogoutTapped(object? sender, TappedEventArgs e) => await Navigation.PopAsync();

    private static string GetEmoji(string type) => type switch
    {
        "TRICYCLE" => "🛺",
        "BUS" => "🚌",
        _ => "🚐"
    };
}
