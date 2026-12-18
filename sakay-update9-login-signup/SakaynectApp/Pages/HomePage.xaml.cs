using System.Text.Json;
using SakaynectApp.Services;

namespace SakaynectApp.Pages;

public record FriendDisplayItem(string FriendName, string StatusText, string RidingVehiclePlate, long? VehicleId, string StatusColor);

public partial class HomePage : ContentPage
{
    private readonly AuthApiService _api;
    private readonly AuthResponse _user;
    private readonly bool _isDriver;
    private bool _isPolling;
    private string _activeVehicleType = "ALL";
    private string _activeRoute = "ALL";
    private TransitStateResponse? _latestState;
    private string? _selectedKind;
    private long _selectedId;
    private long? _followingVehicleId;
    private bool _driverIsRiding;
    private bool _notifiedArrival;
    private bool _isRentSearching;
    private readonly HashSet<long> _ratedRentalIds = new();
    private DateTime _rentOptimisticUntil = DateTime.MinValue;
    private DateTime _arrivedAt = DateTime.MinValue;
    private string _arrivedKey = "";
    private string _rentBannerDismissedKey = "";
    private bool _isMapReady;
    private Dictionary<string, double[][]>? _routes;
    private DateTime _routesFetchedAt = DateTime.MinValue;
    private int _lastBoardSeq = -1;
    private int _boardNotifToken;
    private DateTime _rideLockUntil = DateTime.MinValue;
    private string? _myBoardedPlate;
    private bool _rideCardExpanded;

    // Verified Lipa City, Batangas Landmarks (SM Lipa 13.9546,121.1634 & Robinsons 13.9435,121.1503)
    private static readonly Dictionary<string, (double Lat, double Lng)> LipaPlaces = new()
    {
        ["SM City Lipa"] = (13.9546, 121.1634),
        ["Lipa Public Market"] = (13.9412, 121.1632),
        ["Robinsons Place Lipa"] = (13.9435, 121.1503),
        ["De La Salle Lipa (Marawoy)"] = (13.9579, 121.1636),
        ["Big Ben Complex (Sabang)"] = (13.9482, 121.1605),
        ["Tambo / STAR Tollway"] = (13.9472, 121.1325)
    };

    public HomePage(AuthApiService api, AuthResponse user)
    {
        InitializeComponent();
        _api = api;
        _user = user;
        _isDriver = string.Equals(user.Role, "DRIVER", StringComparison.OrdinalIgnoreCase);

        CommuterTopBar.IsVisible = !_isDriver;
        DriverTopBar.IsVisible = _isDriver;
        RideStartButton.IsVisible = _isDriver;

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

        var placeList = LipaPlaces.Keys.ToList();
        AreaPicker.ItemsSource = placeList;
        AreaPicker.SelectedIndex = 0;

        RoutePicker.ItemsSource = new List<string>
        {
            "ALL",
            "SM City Lipa → Sabang / Big Ben",
            "Lipa Public Market → DLSL Marawoy",
            "SM City Lipa → Robinsons Lipa",
            "Lipa Public Market → Tambo Exit",
            "SM Lipa → STAR Tollway Express"
        };
        RoutePicker.SelectedIndex = 0;

        RentVehiclePicker.ItemsSource = new List<string> { "TRICYCLE", "JEEPNEY", "BUS" };
        RentVehiclePicker.SelectedIndex = 0;
        RentPickupPicker.ItemsSource = placeList;
        RentPickupPicker.SelectedIndex = 0;
        RentDropoffPicker.ItemsSource = placeList;
        RentDropoffPicker.SelectedIndex = 3; // DLSL

        LoadOpenStreetMap();
        InitNotify();   // optional alert layer (see HomePage.Notify.cs)
    }

    private async void LoadOpenStreetMap()
    {
        try
        {
            using var stream = await FileSystem.OpenAppPackageFileAsync("sakay_map.html");
            using var reader = new StreamReader(stream);
            var html = await reader.ReadToEndAsync();
            MapWebView.Source = new HtmlWebViewSource { Html = html };
        }
        catch { }
    }

    private async void OnMapWebViewNavigated(object? sender, WebNavigatedEventArgs e)
    {
        _isMapReady = true;
        if (!_isDriver) await ApplyAreaToMapAsync();
        if (_latestState != null)
            await PushStateToMapAsync(_latestState);
    }

    private async Task EvalMapJsAsync(string script)
    {
        if (!_isMapReady) return;
        try
        {
            await MapWebView.EvaluateJavaScriptAsync(script);
        }
        catch { }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _isPolling = true;
        if (!_isDriver) TripSetupOverlay.IsVisible = true;
        StartLivePolling();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _isPolling = false;
    }

    // 4-second polling cadence (3-5s range)
    private void StartLivePolling()
    {
        _ = Task.Run(async () =>
        {
            while (_isPolling)
            {
                if (_routes == null || (DateTime.UtcNow - _routesFetchedAt).TotalSeconds > 60)
                {
                    var fresh = await _api.GetRoutesAsync();
                    if (fresh != null) { _routes = fresh; _routesFetchedAt = DateTime.UtcNow; }
                }
                var state = await _api.GetLiveStateAsync(_user.Email ?? "", _isDriver ? _user.VehicleType : null);
                if (state != null)
                {
                    _latestState = state;
                    await MainThread.InvokeOnMainThreadAsync(async () => await PushStateToMapAsync(state));
                    _ = NotifyTickAsync(state);   // optional alert layer
                }
                await Task.Delay(4000);
            }
        });
    }

    private static object MakePin(string key, string kind, long id, double lat, double lng, string icon, string top,
        string? sub = null, string? subColor = null, string labelColor = "#0F2954", string? borderColor = null,
        string? vstate = null, string? badge = null, int z = 0, bool selected = false, int? count = null)
        => new { key, kind, id, lat, lng, icon, topText = top, subText = sub, subColor, labelColor, borderColor, state = vstate, badge, zIndex = z, selected, count };

    private object BuildVehiclePin(VehicleDto v, string top, bool mine, FriendLocationDto? friend)
    {
        string sub;
        string subColor;
        if (friend != null)
        {
            sub = $"{friend.FriendName} • {(v.IsRiding ? "riding" : "parked")}";
            subColor = v.IsRiding ? "#047857" : "#64748B";
        }
        else
        {
            sub = v.IsRiding ? "● riding" : "parked";
            subColor = v.IsRiding ? "#047857" : "#64748B";
        }
        string border = mine ? "#2563EB" : (friend != null ? "#7C3AED" : "#2563EB");
        return MakePin($"V:{v.Id}", "VEHICLE", v.Id, v.Lat, v.Lng, GetIcon(v.VehicleType), top, sub, subColor,
            labelColor: top == "FULL" ? "#DC2626" : "#0F2954", borderColor: border,
            vstate: v.IsRiding ? "riding" : "parked", badge: friend != null ? "👋" : null,
            z: mine ? 1000 : (friend != null ? 600 : 100),
            selected: _selectedKind == "VEHICLE" && _selectedId == v.Id);
    }

    private object? RoutePayload(string routeName, string color)
    {
        if (_routes == null || !_routes.TryGetValue(routeName, out var pts) || pts.Length < 2) return null;
        return new { key = $"R:{routeName}:{pts.Length}", pts, color, dashed = false };
    }

    private static object? RentPathPayload(RentalDto r, double[][]? path, string color)
    {
        if (path == null || path.Length < 2) return null;
        return new { key = $"RENT:{r.Id}:{r.Status}:{path.Length}", pts = path, color, dashed = false };
    }

    private async Task PushStateToMapAsync(TransitStateResponse state)
    {
        try
        {
        var pins = new List<object>();
        object? route = null;
        object? dot = null;
        string? focusKey = null;
        bool focusFollow = false;

        var friendsByVehicle = state.FriendLocations
            .Where(f => f.VehicleId.HasValue && f.Lat.HasValue && f.Lng.HasValue)
            .GroupBy(f => f.VehicleId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        if (_isDriver)
        {
            string lockedRoute = _user.LockedRoute ?? "SM City Lipa → Robinsons Lipa";
            var myVehicle = state.Vehicles.FirstOrDefault(v => string.Equals(v.Plate, _user.VehiclePlate, StringComparison.OrdinalIgnoreCase));
            var r = state.ActiveRental;
            bool renting = r != null && (r.Status == "ACCEPTED" || r.Status == "ONGOING" || r.Status == "ARRIVED");
            _driverRenting = renting;

            if (myVehicle != null)
            {
                if (DateTime.UtcNow > _rideLockUntil) _driverIsRiding = myVehicle.IsRiding;
                UpdateRideButtonUI();
                DriverSeatsLabel.Text = myVehicle.Passengers >= myVehicle.Capacity
                    ? $"{myVehicle.Capacity}/{myVehicle.Capacity} FULL"
                    : $"{myVehicle.Passengers}/{myVehicle.Capacity}";
                DriverDirectionLabel.Text = myVehicle.DirectionText;

                // Blue dot = the driver's own device, sitting on the vehicle; camera follows while riding / renting
                dot = new { lat = myVehicle.Lat, lng = myVehicle.Lng };
                focusKey = $"V:{myVehicle.Id}";
                focusFollow = _driverIsRiding || renting;

                pins.Add(BuildVehiclePin(myVehicle, "You", true, null));
            }

            // Friends' vehicles (riding or parked) on the driver's map
            foreach (var f in friendsByVehicle.Values)
            {
                if (myVehicle != null && f.VehicleId == myVehicle.Id) continue;
                var fv = state.Vehicles.FirstOrDefault(v => v.Id == f.VehicleId);
                if (fv == null) continue;
                pins.Add(BuildVehiclePin(fv, f.FriendName, false, f));
            }

            // Driver tapped a friend's vehicle -> follow it (unless busy riding/renting)
            if (_followingVehicleId.HasValue && !(focusFollow))
            {
                var fv = state.Vehicles.FirstOrDefault(v => v.Id == _followingVehicleId.Value);
                if (fv != null) { focusKey = $"V:{fv.Id}"; focusFollow = true; }
            }

            foreach (var s in state.Stops.Where(s => s.RouteName == lockedRoute))
            {
                pins.Add(MakePin($"S:{s.Id}", "STOP", s.Id, s.Lat, s.Lng, "PERSON", s.Name,
                    sub: $"{s.WaitingCount} waiting", subColor: s.WaitingCount > 0 ? "#EA580C" : "#94A3B8",
                    z: 50, count: s.WaitingCount));
            }

            // Subtle Rent Notification Pill for Driver
            if (state.PendingRentRequest != null && state.ActiveRental == null)
            {
                var req = state.PendingRentRequest;
                DriverRentToastText.Text = $"{req.PickupLocation} → {req.DropoffLocation}";
                DriverRentMetaLabel.Text = $"{req.PassengerCount} passenger{(req.PassengerCount == 1 ? "" : "s")} • {req.VehicleType.ToLowerInvariant()}";
                DriverRentFareLabel.Text = $"₱{req.FareAmount}";
                DriverRentToast.IsVisible = true;
            }
            else
            {
                DriverRentToast.IsVisible = false;
            }

            if (renting && r != null)
            {
                DriverActiveRentBar.IsVisible = true;
                if (r.Status == "ACCEPTED")
                {
                    pins.Add(MakePin($"P:{r.Id}", "STOP", r.Id, r.PickupLat, r.PickupLng, "PERSON", $"Pickup: {r.CommuterName}",
                        labelColor: "#2563EB", borderColor: "#2563EB", z: 400));
                }
                pins.Add(MakePin($"D:{r.Id}", "STOP", r.Id + 9000, r.DropoffLat, r.DropoffLng, "FLAG", r.DropoffLocation,
                    labelColor: "#047857", borderColor: "#047857", z: 400));

                DriverRentPaxLabel.Text = r.PassengerCount.ToString();
                DriverRentFareTotalLabel.Text = $"₱{r.FareAmount}";
                DriverRentKmLabel.Text = state.TripInfo is { Mode: "RENT" } ti ? $"{ti.KmToGo:0.0} km" : "—";

                if (r.Status == "ACCEPTED")
                {
                    DriverRentPhaseLabel.Text = "PICKING UP";
                    DriverActiveRentLabel.Text = $"Picking up {r.CommuterName} at {r.PickupLocation}";
                    DriverRentActionBtnText.Text = "Start Rent Trip";
                    DriverRentActionBtn.BackgroundColor = Color.FromArgb("#2563EB");
                    route = RentPathPayload(r, state.ActiveRoutePath, "#2563EB");
                }
                else if (r.Status == "ONGOING")
                {
                    DriverRentPhaseLabel.Text = "ON TRIP";
                    DriverActiveRentLabel.Text = $"Heading to {r.DropoffLocation}";
                    DriverRentActionBtnText.Text = "Done Renting";
                    DriverRentActionBtn.BackgroundColor = Color.FromArgb("#047857");
                    route = RentPathPayload(r, state.ActiveRoutePath, "#047857");
                }
                else if (r.Status == "ARRIVED")
                {
                    DriverRentPhaseLabel.Text = "ARRIVED";
                    DriverActiveRentLabel.Text = $"Arrived at {r.DropoffLocation}!";
                    DriverRentActionBtnText.Text = "Done Renting";
                    DriverRentActionBtn.BackgroundColor = Color.FromArgb("#047857");
                    if (!_notifiedArrival)
                    {
                        _notifiedArrival = true;
                        await ShowTripSummaryModalAsync(r, null, isDriverView: true);
                    }
                }
            }
            else
            {
                DriverActiveRentBar.IsVisible = false;
                _notifiedArrival = false;
                // Road highlight exists ONLY while Start Ride is on; Stop Ride removes it
                if (_driverIsRiding) route = RoutePayload(lockedRoute, "#2563EB");
            }

            UpdateDriverTripPanel(_driverIsRiding && !renting ? state.TripInfo : null);
            await HandleBoardEventAsync(state.BoardEvent);
        }
        else
        {
            // ===== COMMUTER SIDE =====
            var r = state.ActiveRental;
            VehicleDto? rentedVeh = null;
            if (r != null && !string.IsNullOrEmpty(r.DriverPlate))
                rentedVeh = state.Vehicles.FirstOrDefault(v => string.Equals(v.Plate, r.DriverPlate, StringComparison.OrdinalIgnoreCase));
            bool rentLive = r != null && rentedVeh != null && (r.Status == "ACCEPTED" || r.Status == "ONGOING" || r.Status == "ARRIVED");
            VehicleDto? boardedVeh = string.IsNullOrEmpty(state.MyBoardedPlate)
                ? null : state.Vehicles.FirstOrDefault(v => string.Equals(v.Plate, state.MyBoardedPlate, StringComparison.OrdinalIgnoreCase));
            _myBoardedPlate = boardedVeh?.Plate;
            VehicleDto? followed = _followingVehicleId.HasValue
                ? state.Vehicles.FirstOrDefault(v => v.Id == _followingVehicleId.Value) : null;

            foreach (var t in state.Todas.Where(t =>
                (_activeRoute == "ALL" || t.RouteName == _activeRoute) &&
                (_activeVehicleType == "ALL" || t.VehicleType == _activeVehicleType)))
            {
                string noun = TodaNoun(t.VehicleType);
                bool none = t.ParkedInside <= 0;
                pins.Add(MakePin($"T:{t.Id}", "TODA", t.Id, t.Lat, t.Lng, "TODA",
                    $"{t.Name} • {t.ParkedInside}/{t.Capacity} {noun}",
                    sub: none ? "None available right now" : $"{t.ParkedInside} ready to go",
                    subColor: none ? "#DC2626" : "#1E3A8A", z: 10));
            }

            foreach (var v in state.Vehicles)
            {
                friendsByVehicle.TryGetValue(v.Id, out var friend);
                bool passesFilter =
                    (_activeRoute == "ALL" || v.RouteName == _activeRoute) &&
                    (_activeVehicleType == "ALL" || v.VehicleType == _activeVehicleType);
                bool forced = friend != null || (rentedVeh != null && v.Id == rentedVeh.Id) || (followed != null && v.Id == followed.Id)
                    || (boardedVeh != null && v.Id == boardedVeh.Id);
                // A vehicle that is not riding is still sitting inside its TODA; it only appears on the map once it leaves
                if (!v.IsRiding && !forced) continue;
                if (!passesFilter && !forced) continue;

                bool full = v.Passengers >= v.Capacity;
                pins.Add(BuildVehiclePin(v, full ? "FULL" : $"{v.Passengers}/{v.Capacity}", false, friend));
            }

            // Blue dot: sits at the pickup spot, and rides with the vehicle once the driver starts the trip
            if (r != null && rentedVeh != null && (r.Status == "ONGOING" || r.Status == "ARRIVED"))
                dot = new { lat = rentedVeh.Lat, lng = rentedVeh.Lng };
            else if (boardedVeh != null)
                dot = new { lat = boardedVeh.Lat, lng = boardedVeh.Lng };   // you are inside this vehicle
            else if (r != null && (r.Status == "SEARCHING" || r.Status == "ACCEPTED"))
                dot = new { lat = r.PickupLat, lng = r.PickupLng };

            if (rentLive && rentedVeh != null && r != null)
            {
                focusKey = $"V:{rentedVeh.Id}";
                focusFollow = true;
                if (r.Status == "ACCEPTED") route = RentPathPayload(r, state.ActiveRoutePath, "#2563EB");
                else if (r.Status == "ONGOING") route = RentPathPayload(r, state.ActiveRoutePath, "#047857");
            }
            else if (boardedVeh != null)
            {
                focusKey = $"V:{boardedVeh.Id}";
                focusFollow = true;
                if (boardedVeh.IsRiding) route = RoutePayload(boardedVeh.RouteName, "#2563EB");
            }
            else if (followed != null)
            {
                // Tapped a jeep (or a friend's ride): follow it, highlight its road only while it is riding
                focusKey = $"V:{followed.Id}";
                focusFollow = true;
                if (followed.IsRiding) route = RoutePayload(followed.RouteName, "#2563EB");
            }

            if (r != null)
            {
                _isRentSearching = r.Status == "SEARCHING";
                if (r.Status == "COMPLETED")
                {
                    CommuterRentStatusBanner.IsVisible = false;
                    if (!_ratedRentalIds.Contains(r.Id)) RateModalOverlay.IsVisible = true;
                }
                else
                {
                    // "You have arrived" only stays 8 s; any status can be dismissed by tapping it
                    string key = $"{r.Id}:{r.Status}";
                    if (r.Status == "ARRIVED" && _arrivedKey != key) { _arrivedKey = key; _arrivedAt = DateTime.UtcNow; }
                    bool expired = r.Status == "ARRIVED" && (DateTime.UtcNow - _arrivedAt).TotalSeconds > 8;
                    CommuterRentStatusBanner.IsVisible = !expired && _rentBannerDismissedKey != key;
                    RentSearchSpinner.IsRunning = r.Status == "SEARCHING";
                    RentSearchSpinner.IsVisible = r.Status == "SEARCHING";
                    CommuterRentStatusText.Text = r.Status switch
                    {
                        "SEARCHING" => $"Searching for available {r.VehicleType} (₱{r.FareAmount})...",
                        "ACCEPTED" => $"{r.DriverPlate} accepted! Heading to {r.PickupLocation}",
                        "ONGOING" => $"On the way to {r.DropoffLocation} ({r.DriverPlate})",
                        "ARRIVED" => $"You have arrived at {r.DropoffLocation}!",
                        _ => ""
                    };
                    pins.Add(MakePin($"D:{r.Id}", "STOP", r.Id + 9000, r.DropoffLat, r.DropoffLng, "FLAG", r.DropoffLocation,
                        labelColor: "#047857", borderColor: "#047857", z: 400));
                }
            }
            else if (DateTime.UtcNow > _rentOptimisticUntil)
            {
                // no active rental on the server any more (finished, rated, declined, cancelled): nothing may stay on screen
                _isRentSearching = false;
                CommuterRentStatusBanner.IsVisible = false;
            }
        }

        object? focus = focusKey == null ? null : new { key = focusKey, follow = focusFollow, zoom = 16 };
        var payloadJson = JsonSerializer.Serialize(new { pins, route, dot, focus });
        await EvalMapJsAsync($"renderLiveState({payloadJson})");

        FriendsCollection.ItemsSource = state.FriendLocations.Select(f =>
            new FriendDisplayItem(
                f.FriendName,
                f.StatusText,
                f.Plate ?? "",
                f.VehicleId,
                f.VehicleId == null ? "#94A3B8" : (f.Riding ? "#047857" : "#64748B"))
        ).ToList();

        UpdateSelectedCard();
        }
        catch { }
    }

    // ===== Driver bottom trip panel (passengers / route / km / standard fare) =====
    private void UpdateDriverTripPanel(TripInfoDto? t)
    {
        if (t == null)
        {
            // Ride just started and the first update has not arrived yet
            TripPanelTitle.Text = "🟢 ON RIDE";
            TripPanelRouteLabel.Text = _user.LockedRoute ?? "";
            TripStopBtn.IsVisible = true;
            return;
        }
        bool rent = t.Mode == "RENT";
        TripPanelTitle.Text = rent ? "🚗 RENT TRIP" : "🟢 ON RIDE";
        TripPanelRouteLabel.Text = t.RouteName;
        TripStopBtn.IsVisible = !rent;
        TripPassengersLabel.Text = rent ? $"{t.Passengers}" : $"{t.Passengers}/{t.Capacity}";
        TripBoardedLabel.Text = rent ? "—" : $"{t.Boarded}";
        TripKmLabel.Text = $"{t.KmToGo:0.0} km";
        TripFareLabel.Text = $"₱{t.FarePerPax}";
        TripEarningsLabel.Text = $"₱{t.EstimatedEarnings}";
        TripPanelNoteLabel.Text = rent
            ? "Fixed rent fare for the whole group"
            : $"Standard fare ₱{t.FarePerPax}/pax × {t.Boarded} boarded";
    }

    // ===== "3 waiting boarded your jeep" notification =====
    private async Task HandleBoardEventAsync(BoardEventDto? ev)
    {
        if (ev == null) return;
        if (_lastBoardSeq < 0) { _lastBoardSeq = ev.Seq; return; }   // don't replay old events on first load
        if (ev.Seq <= _lastBoardSeq) return;
        _lastBoardSeq = ev.Seq;

        int token = ++_boardNotifToken;
        BoardNotifTitle.Text = ev.Count == 1 ? "1 passenger boarded!" : $"{ev.Count} passengers boarded!";
        BoardNotifSub.Text = $"{ev.StopName}  •  +₱{ev.Earned}";
        BoardNotifCard.IsVisible = true;
        BoardNotifCard.Opacity = 0;
        BoardNotifCard.TranslationY = -30;
        await Task.WhenAll(
            BoardNotifCard.FadeToAsync(1, 220, Easing.CubicOut),
            BoardNotifCard.TranslateToAsync(0, 0, 320, Easing.SpringOut));
        await Task.Delay(4200);
        if (token != _boardNotifToken) return;                         // a newer one took over
        await Task.WhenAll(
            BoardNotifCard.FadeToAsync(0, 260, Easing.CubicIn),
            BoardNotifCard.TranslateToAsync(0, -20, 260, Easing.CubicIn));
        if (token == _boardNotifToken) BoardNotifCard.IsVisible = false;
    }

    private async Task ApplyAreaToMapAsync()
    {
        string area = AreaPicker.SelectedItem?.ToString() ?? "SM City Lipa";
        if (LipaPlaces.TryGetValue(area, out var c))
            await EvalMapJsAsync($"setUserLocation({c.Lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}, {c.Lng.ToString(System.Globalization.CultureInfo.InvariantCulture)})");
    }

    private void SetFollowChip(bool on)
    {
        UnlockCameraChip.IsVisible = on && !_isDriver;
        DriverUnlockCameraChip.IsVisible = on && _isDriver;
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
            if (_selectedKind == "VEHICLE" && !(_isDriver && _latestState?.Vehicles.Any(v => v.Id == id && string.Equals(v.Plate, _user.VehiclePlate, StringComparison.OrdinalIgnoreCase)) == true))
            {
                _followingVehicleId = id;
                SetFollowChip(true);
                _ = EvalMapJsAsync("resumeFollow()");
                if (_latestState != null) _ = PushStateToMapAsync(_latestState);
            }
            UpdateSelectedCard();
        }
    }

    private void OnUnlockCameraTapped(object? sender, TappedEventArgs e)
    {
        _followingVehicleId = null;
        SetFollowChip(false);
        if (_latestState != null) _ = PushStateToMapAsync(_latestState);
    }

    private void UpdateSelectedCard()
    {
        if (_latestState == null || string.IsNullOrEmpty(_selectedKind) || (_isDriver && (_driverIsRiding || _driverRenting)))
        {
            SelectedDetailCard.IsVisible = false;   // the driver's ride panel takes over while riding
            return;
        }

        if (_selectedKind == "TODA")
        {
            var t = _latestState.Todas.FirstOrDefault(x => x.Id == _selectedId);
            if (t == null) return;
            SelectedDetailCard.IsVisible = true;
            DetailTitleLabel.Text = t.Name;
            DetailSubtitleLabel.Text = $"Route: {t.RouteName}";
            DetailRightBadge.Text = $"{t.ParkedInside} available";
            DetailBottomLeft.Text = $"{TodaNoun(t.VehicleType)} inside: {t.ParkedInside}/{t.Capacity}";
            DetailBottomRight.Text = t.ParkedInside <= 0 ? "All are out on the road" : $"{t.ParkedInside} ready to go";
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
            var inside = _latestState.FriendLocations
                .Where(f => string.Equals(f.Plate, v.Plate, StringComparison.OrdinalIgnoreCase))
                .Select(f => f.FriendName).ToList();
            SelectedDetailCard.IsVisible = true;
            DetailTitleLabel.Text = $"{v.Label} • {v.Plate}";
            DetailSubtitleLabel.Text = $"Route: {v.RouteName}";
            int seatsLeft = v.Capacity - v.Passengers;
            DetailRightBadge.Text = full ? "PUNO" : (seatsLeft == 1 ? "1 seat left" : $"{seatsLeft} seats left");
            DetailRightBadge.TextColor = Color.FromArgb(full ? "#DC2626" : (seatsLeft <= 2 ? "#F97316" : "#047857"));
            DetailBottomLeft.Text = $"Occupancy: {v.Passengers}/{v.Capacity}";
            DetailBottomRight.Text = v.IsRiding ? "🟢 On the road" : "⚪ Waiting at TODA";
            DetailRatingLabel.IsVisible = true;
            if (_nfyState?.Ratings != null && _nfyState.Ratings.TryGetValue(v.Plate.ToUpperInvariant(), out var rt) && rt.Count > 0)
            {
                int full5 = (int)Math.Round(rt.Avg);
                DetailRatingLabel.Text = $"{new string('★', full5)}{new string('☆', 5 - full5)}  {rt.Avg:0.0} • {rt.Count} rating{(rt.Count == 1 ? "" : "s")}";
            }
            else DetailRatingLabel.Text = "☆☆☆☆☆  No ratings yet";
            DetailFriendsLabel.IsVisible = true;
            DetailFriendsLabel.Text = inside.Count > 0
                ? $"👋 Your friend{(inside.Count > 1 ? "s" : "")} inside: {string.Join(", ", inside)}"
                : "None of your friends are inside";
            DetailFriendsLabel.TextColor = Color.FromArgb(inside.Count > 0 ? "#7C3AED" : "#94A3B8");

            bool canRide = !_isDriver && v.IsRiding;
            RideVehicleBtn.IsVisible = canRide;
            if (canRide)
            {
                bool mine = string.Equals(_myBoardedPlate, v.Plate, StringComparison.OrdinalIgnoreCase);
                RideVehicleBtnText.Text = mine ? "Get off" : "🚌  Ride this vehicle";
                RideVehicleBtn.BackgroundColor = Color.FromArgb(mine ? "#DC2626" : "#2563EB");
            }
            return;
        }
        DetailFriendsLabel.IsVisible = false;
        DetailRatingLabel.IsVisible = false;
        RideVehicleBtn.IsVisible = false;
    }

    private async void OnRideVehicleTapped(object? sender, TappedEventArgs e)
    {
        if (_latestState == null || _selectedKind != "VEHICLE") return;
        var v = _latestState.Vehicles.FirstOrDefault(x => x.Id == _selectedId);
        if (v == null || string.IsNullOrEmpty(_user.Email)) return;

        bool mine = string.Equals(_myBoardedPlate, v.Plate, StringComparison.OrdinalIgnoreCase);
        if (mine)
        {
            await _api.LeaveVehicleAsync(_user.Email);
            _myBoardedPlate = null;
        }
        else
        {
            await _api.BoardVehicleAsync(_user.Email, v.Plate);
            _myBoardedPlate = v.Plate;
            _followingVehicleId = null;
            SetFollowChip(false);
            await EvalMapJsAsync("resumeFollow()");
        }
        var state = await _api.GetLiveStateAsync(_user.Email, null);
        if (state != null) { _latestState = state; await PushStateToMapAsync(state); }
    }

    private async void OnToggleDriverRideTapped(object? sender, TappedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_user.VehiclePlate)) return;
        _driverIsRiding = !_driverIsRiding;
        _rideLockUntil = DateTime.UtcNow.AddSeconds(4);
        UpdateRideButtonUI();
        await _api.ToggleDriverRideAsync(_user.VehiclePlate, _driverIsRiding);
        var state = await _api.GetLiveStateAsync(_user.Email ?? "", _user.VehicleType);
        if (state != null)
        {
            _latestState = state;
            await PushStateToMapAsync(state);
        }
    }

    private bool _driverRenting;
    private int _rideCardToken;

    // Start Ride button (medium pill) <-> expanded info card with the Stop button, in the same spot
    private bool _rentLayoutOn;

    private void UpdateRideButtonUI()
    {
        ApplyRentLayout(_driverRenting);
        if (!_driverRenting) _ = AnimateRideCardAsync(_driverIsRiding);
    }

    // While a rent is accepted the driver sees ONLY the rent card; when it ends everything returns to normal.
    private void ApplyRentLayout(bool rent)
    {
        if (!_isDriver || rent == _rentLayoutOn) return;
        _rentLayoutOn = rent;
        _rideCardToken++;                                   // cancel any running Start/Stop animation
        if (rent)
        {
            RideStartButton.IsVisible = false;
            DriverTripPanel.IsVisible = false;
            _rideCardExpanded = false;
            _selectedKind = null;
            SelectedDetailCard.IsVisible = false;
            _followingVehicleId = null;
            SetFollowChip(false);
        }
        else
        {
            RideStartButton.Opacity = 1; RideStartButton.Scale = 1;
            DriverTripPanel.Opacity = 1; DriverTripPanel.Scale = 1;
            RideStartButton.IsVisible = !_driverIsRiding;
            DriverTripPanel.IsVisible = _driverIsRiding;
            _rideCardExpanded = _driverIsRiding;
        }
    }

    private async Task AnimateRideCardAsync(bool expand)
    {
        if (!_isDriver) return;
        if (expand == _rideCardExpanded) return;
        _rideCardExpanded = expand;
        int token = ++_rideCardToken;

        if (expand)
        {
            // starting a ride: drop any selected TODA/vehicle card and stop following a friend
            _selectedKind = null;
            SelectedDetailCard.IsVisible = false;
            _followingVehicleId = null;
            SetFollowChip(false);

            await Task.WhenAll(
                RideStartButton.FadeToAsync(0, 120, Easing.CubicIn),
                RideStartButton.ScaleToAsync(0.7, 120, Easing.CubicIn));
            if (token != _rideCardToken) return;
            RideStartButton.IsVisible = false;

            DriverTripPanel.AnchorX = 0.5;
            DriverTripPanel.AnchorY = 1;
            DriverTripPanel.Opacity = 0;
            DriverTripPanel.Scale = 0.55;
            DriverTripPanel.IsVisible = true;
            await Task.WhenAll(
                DriverTripPanel.FadeToAsync(1, 200, Easing.CubicOut),
                DriverTripPanel.ScaleToAsync(1.0, 340, Easing.SpringOut));
        }
        else
        {
            await Task.WhenAll(
                DriverTripPanel.FadeToAsync(0, 160, Easing.CubicIn),
                DriverTripPanel.ScaleToAsync(0.6, 160, Easing.CubicIn));
            if (token != _rideCardToken) return;
            DriverTripPanel.IsVisible = false;

            RideStartButton.AnchorX = 0.5;
            RideStartButton.AnchorY = 1;
            RideStartButton.Opacity = 0;
            RideStartButton.Scale = 0.7;
            RideStartButton.IsVisible = true;
            await Task.WhenAll(
                RideStartButton.FadeToAsync(1, 180, Easing.CubicOut),
                RideStartButton.ScaleToAsync(1.0, 280, Easing.SpringOut));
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

    // Driver Rent Handlers
    private async void OnAcceptRentTapped(object? sender, TappedEventArgs e)
    {
        var req = _latestState?.PendingRentRequest;
        if (req == null) return;
        await _api.RespondRentalAsync(req.Id, true, _user.Email ?? "", _user.VehiclePlate ?? "");
        DriverRentToast.IsVisible = false;
    }

    private async void OnDeclineRentTapped(object? sender, TappedEventArgs e)
    {
        var req = _latestState?.PendingRentRequest;
        if (req == null) return;
        await _api.RespondRentalAsync(req.Id, false, _user.Email ?? "", _user.VehiclePlate ?? "");
        DriverRentToast.IsVisible = false;
    }

    private async void OnDriverRentActionTapped(object? sender, TappedEventArgs e)
    {
        var r = _latestState?.ActiveRental;
        if (r == null) return;
        if (r.Status == "ACCEPTED")
            await _api.StartRentalTripAsync(r.Id);
        else
            await _api.CompleteRentalTripAsync(r.Id);
    }

    // Commuter Rent Modal Handlers
    private void OnOpenRentModalTapped(object? sender, TappedEventArgs e)
    {
        UpdateRentFarePreview();
        RentModalOverlay.IsVisible = true;
    }

    private void OnCloseRentModalTapped(object? sender, TappedEventArgs e) => RentModalOverlay.IsVisible = false;

    private void OnRentInputsChanged(object? sender, EventArgs e) => UpdateRentFarePreview();

    private void UpdateRentFarePreview()
    {
        string type = RentVehiclePicker.SelectedItem?.ToString() ?? "TRICYCLE";
        int pax = int.TryParse(RentPaxEntry.Text, out int p) ? Math.Max(1, p) : 1;
        string pName = RentPickupPicker.SelectedItem?.ToString() ?? "SM City Lipa";
        string dName = RentDropoffPicker.SelectedItem?.ToString() ?? "De La Salle Lipa (Marawoy)";
        var p1 = LipaPlaces[pName];
        var p2 = LipaPlaces[dName];
        double km = Math.Max(1.5, Math.Sqrt(Math.Pow(p2.Lat - p1.Lat, 2) + Math.Pow(p2.Lng - p1.Lng, 2)) * 111.0);
        int baseFare = type == "BUS" ? 450 : (type == "JEEPNEY" ? 260 : 95);
        int cost = (int)Math.Round(baseFare + (km * 28) + (pax * 12));
        RentEstimatedFareLabel.Text = $"Fixed Fare: ₱{cost}";
    }

    private async void OnConfirmRentTapped(object? sender, TappedEventArgs e)
    {
        string type = RentVehiclePicker.SelectedItem?.ToString() ?? "TRICYCLE";
        int pax = int.TryParse(RentPaxEntry.Text, out int p) ? Math.Max(1, p) : 1;
        string pName = RentPickupPicker.SelectedItem?.ToString() ?? "SM City Lipa";
        string dName = RentDropoffPicker.SelectedItem?.ToString() ?? "De La Salle Lipa (Marawoy)";
        var p1 = LipaPlaces[pName];
        var p2 = LipaPlaces[dName];

        RentModalOverlay.IsVisible = false;
        _isRentSearching = true;
        _rentOptimisticUntil = DateTime.UtcNow.AddSeconds(8);   // keep the banner until the server's first answer
        CommuterRentStatusBanner.IsVisible = true;
        RentSearchSpinner.IsVisible = true;
        RentSearchSpinner.IsRunning = true;
        CommuterRentStatusText.Text = $"Searching for available {type}...";

        var created = await _api.RequestRentalAsync(
            _user.Email ?? "", _user.FullName ?? "Commuter", type, pax,
            pName, p1.Lat, p1.Lng, dName, p2.Lat, p2.Lng);

        if (created == null)
        {
            _isRentSearching = false;
            CommuterRentStatusBanner.IsVisible = false;
            await DisplayAlert("Rent Error", "Could not create rental request. Make sure you re-ran sql/schema.sql in Supabase and restarted Eclipse.", "OK");
        }
        else
        {
            CommuterRentStatusText.Text = $"Searching for available {type} (₱{created.FareAmount})...";
        }
    }

    private void OnRentBannerTapped(object? sender, TappedEventArgs e)
    {
        var r = _latestState?.ActiveRental;
        if (r != null) _rentBannerDismissedKey = $"{r.Id}:{r.Status}";
        CommuterRentStatusBanner.IsVisible = false;
    }

    private async void SubmitRating(int stars)
    {
        RateModalOverlay.IsVisible = false;
        var rental = _latestState?.ActiveRental;
        if (rental != null)
        {
            _ratedRentalIds.Add(rental.Id);   // stops the next poll from re-opening the rating pop-up
            await _api.RateRentalAsync(rental.Id, stars);
            await ShowTripSummaryModalAsync(rental, stars, isDriverView: false);
        }
    }

    private async Task ShowTripSummaryModalAsync(RentalDto r, int? stars, bool isDriverView)
    {
        SummarySubtitleLabel.Text = isDriverView
            ? $"You have arrived at {r.DropoffLocation}! Tap 'Done Renting' when ready."
            : "Salamat! Your trip receipt is below.";
        SummaryRouteLabel.Text = $"{r.PickupLocation} → {r.DropoffLocation}";
        SummaryVehicleLabel.Text = $"{r.VehicleType} ({r.DriverPlate ?? "Sakay!"})";
        SummaryPaxLabel.Text = $"{r.PassengerCount} pax";
        SummaryFareTitleLabel.Text = isDriverView ? "Fare Earned:" : "Total Paid:";
        SummaryFareLabel.Text = $"₱{r.FareAmount}";
        SummaryCloseBtnText.Text = isDriverView ? "Got it!" : "Salamat!";

        if (stars.HasValue)
        {
            SummaryRatingLabel.IsVisible = true;
            SummaryRatingLabel.Text = $"Rated: {new string('⭐', stars.Value)} ({stars.Value}/5)";
        }
        else
        {
            SummaryRatingLabel.IsVisible = false;
        }

        TripSummaryModalOverlay.IsVisible = true;
        TripSummaryCard.Scale = 0.78;
        TripSummaryCard.Opacity = 0;
        PopperLeft.Rotation = -25;
        PopperRight.Rotation = 25;

        await Task.WhenAll(
            TripSummaryCard.FadeToAsync(1, 220, Easing.CubicOut),
            TripSummaryCard.ScaleToAsync(1.0, 320, Easing.SpringOut),
            PopperLeft.RotateToAsync(12, 360, Easing.SpringOut),
            PopperRight.RotateToAsync(-12, 360, Easing.SpringOut)
        );
        await Task.WhenAll(
            PopperLeft.ScaleToAsync(1.25, 160, Easing.SpringOut),
            PopperRight.ScaleToAsync(1.25, 160, Easing.SpringOut)
        );
        await Task.WhenAll(
            PopperLeft.ScaleToAsync(1.0, 180, Easing.CubicOut),
            PopperRight.ScaleToAsync(1.0, 180, Easing.CubicOut)
        );
    }

    private void OnCloseTripSummaryTapped(object? sender, TappedEventArgs e)
    {
        TripSummaryModalOverlay.IsVisible = false;
    }

    private void OnRate1(object? sender, TappedEventArgs e) => SubmitRating(1);
    private void OnRate2(object? sender, TappedEventArgs e) => SubmitRating(2);
    private void OnRate3(object? sender, TappedEventArgs e) => SubmitRating(3);
    private void OnRate4(object? sender, TappedEventArgs e) => SubmitRating(4);
    private void OnRate5(object? sender, TappedEventArgs e) => SubmitRating(5);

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
        string area = AreaPicker.SelectedItem?.ToString() ?? "SM City Lipa";

        CommuterLocationLabel.Text = area;
        CommuterFilterLabel.Text = $"{vehicleType} • {(_activeRoute == "ALL" ? "All Routes" : _activeRoute)}";
        TripSetupOverlay.IsVisible = false;

        await ApplyAreaToMapAsync();

        if (_latestState != null) await PushStateToMapAsync(_latestState);
    }

    private async void OnZoomInTapped(object? sender, TappedEventArgs e) => await EvalMapJsAsync("zoomBy(1)");
    private async void OnZoomOutTapped(object? sender, TappedEventArgs e) => await EvalMapJsAsync("zoomBy(-1)");
    private async void OnRecenterTapped(object? sender, TappedEventArgs e)
    {
        bool busy = _followingVehicleId.HasValue
            || (_latestState?.ActiveRental is { } r && (r.Status == "ACCEPTED" || r.Status == "ONGOING" || r.Status == "ARRIVED"))
            || (_isDriver && _driverIsRiding);
        if (busy || _isDriver)
        {
            await EvalMapJsAsync("resumeFollow()");   // jump back to the followed vehicle / driver and keep following
            return;
        }
        await ApplyAreaToMapAsync();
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

    private async void OnFriendTapped(object? sender, TappedEventArgs e)
    {
        if (e.Parameter is not long vehicleId)
        {
            await DisplayAlert("Friend offline", "This friend isn't on a vehicle right now.", "OK");
            return;
        }
        _selectedKind = "VEHICLE";
        _selectedId = vehicleId;
        _followingVehicleId = vehicleId;
        SetFollowChip(true);
        SwitchBottomTab("MAP");
        await EvalMapJsAsync("resumeFollow()");
        if (_latestState != null) await PushStateToMapAsync(_latestState);
    }

    private async void OnAddFriendTapped(object? sender, TappedEventArgs e)
    {
        string? name = await DisplayPromptAsync("Add Friend", "Enter friend's name:");
        if (string.IsNullOrWhiteSpace(name)) return;
        await _api.AddFriendAsync(_user.Email ?? "", name, _isDriver ? "DRIVER" : "COMMUTER");
    }

    private async void OnLogoutTapped(object? sender, TappedEventArgs e) => await Navigation.PopAsync();

    private static string TodaNoun(string type) => type switch
    {
        "TRICYCLE" => "trikes",
        "BUS" => "buses",
        _ => "jeeps"
    };

    private static string GetIcon(string type) => type switch
    {
        "TRICYCLE" => "TRICYCLE",
        "BUS" => "BUS",
        _ => "JEEPNEY"
    };
}
