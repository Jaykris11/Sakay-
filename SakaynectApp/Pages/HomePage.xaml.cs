using System.Text.Json;
using SakaynectApp.Services;

namespace SakaynectApp.Pages;

public record FriendDisplayItem(string FriendName, string StatusText, string RidingVehiclePlate);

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
    private bool _isMapReady;
    private bool _driverCenteredOnce;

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
                var state = await _api.GetLiveStateAsync(_user.Email ?? "", _isDriver ? _user.VehicleType : null);
                if (state != null)
                {
                    _latestState = state;
                    await MainThread.InvokeOnMainThreadAsync(async () => await PushStateToMapAsync(state));
                }
                await Task.Delay(4000);
            }
        });
    }

    private async Task PushStateToMapAsync(TransitStateResponse state)
    {
        try
        {
        var pins = new List<object>();
        double[][]? polyline = null;
        double[][]? roadRoute = null;
        string? roadColor = null;
        double? followLat = null;
        double? followLng = null;
        bool moveUserDot = false;

        if (_isDriver)
        {
            string lockedRoute = _user.LockedRoute ?? "SM City Lipa → Robinsons Lipa";
            var myVehicle = state.Vehicles.FirstOrDefault(v => string.Equals(v.Plate, _user.VehiclePlate, StringComparison.OrdinalIgnoreCase));

            if (myVehicle != null)
            {
                _driverIsRiding = myVehicle.IsRiding;
                UpdateRideButtonUI();
                DriverSeatsLabel.Text = myVehicle.Passengers >= myVehicle.Capacity
                    ? $"{myVehicle.Capacity}/{myVehicle.Capacity} FULL"
                    : $"{myVehicle.Passengers}/{myVehicle.Capacity}";
                DriverDirectionLabel.Text = myVehicle.DirectionText;

                // Center on driver's vehicle on first load, and continuously follow when riding or on a rental
                if (!_driverCenteredOnce || myVehicle.IsRiding || state.ActiveRental != null)
                {
                    _driverCenteredOnce = true;
                    followLat = myVehicle.Lat;
                    followLng = myVehicle.Lng;
                }

                pins.Add(new
                {
                    kind = "VEHICLE", id = myVehicle.Id, lat = myVehicle.Lat, lng = myVehicle.Lng,
                    emoji = GetEmoji(myVehicle.VehicleType), topText = "You",
                    labelColor = "#0F2954", borderColor = "#2563EB", zIndex = 1000
                });
            }

            foreach (var s in state.Stops.Where(s => s.RouteName == lockedRoute))
            {
                pins.Add(new
                {
                    kind = "STOP", id = s.Id, lat = s.Lat, lng = s.Lng,
                    emoji = "🙋", topText = $"{s.WaitingCount} waiting",
                    labelColor = "#0F2954", borderColor = "#0F2954"
                });
            }

            // Subtle Rent Notification Pill for Driver
            if (state.PendingRentRequest != null && state.ActiveRental == null)
            {
                var req = state.PendingRentRequest;
                DriverRentToastText.Text = $"Rent: {req.PassengerCount} pax • {req.PickupLocation} → {req.DropoffLocation} (₱{req.FareAmount})";
                DriverRentToast.IsVisible = true;
            }
            else
            {
                DriverRentToast.IsVisible = false;
            }

            // Active Rental Routing for Driver (Real Road Route: Vehicle -> Pickup -> Dropoff)
            if (state.ActiveRental != null)
            {
                var r = state.ActiveRental;
                DriverActiveRentBar.IsVisible = true;
                if (r.Status == "ACCEPTED")
                {
                    pins.Add(new
                    {
                        kind = "STOP", id = r.Id, lat = r.PickupLat, lng = r.PickupLng,
                        emoji = "🙋", topText = $"Pickup: {r.CommuterName}",
                        labelColor = "#2563EB", borderColor = "#2563EB", zIndex = 400
                    });
                }
                pins.Add(new
                {
                    kind = "STOP", id = r.Id + 9000, lat = r.DropoffLat, lng = r.DropoffLng,
                    emoji = "🏁", topText = r.DropoffLocation,
                    labelColor = "#047857", borderColor = "#047857", zIndex = 400
                });

                if (r.Status == "ACCEPTED")
                {
                    DriverActiveRentLabel.Text = $"Picking up {r.CommuterName} at {r.PickupLocation}";
                    DriverRentActionBtnText.Text = "Start Rent Trip";
                    if (myVehicle != null)
                    {
                        roadRoute = new[] { new[] { myVehicle.Lat, myVehicle.Lng }, new[] { r.PickupLat, r.PickupLng }, new[] { r.DropoffLat, r.DropoffLng } };
                        roadColor = "#2563EB";
                    }
                }
                else if (r.Status == "ONGOING")
                {
                    DriverActiveRentLabel.Text = $"Routing to {r.DropoffLocation} (₱{r.FareAmount})";
                    DriverRentActionBtnText.Text = "Done Renting";
                    if (myVehicle != null)
                    {
                        roadRoute = new[] { new[] { myVehicle.Lat, myVehicle.Lng }, new[] { r.DropoffLat, r.DropoffLng } };
                        roadColor = "#047857";
                    }
                }
                else if (r.Status == "ARRIVED")
                {
                    DriverActiveRentLabel.Text = $"Arrived at {r.DropoffLocation}!";
                    DriverRentActionBtnText.Text = "Done Renting";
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
                if (_driverIsRiding && state.RouteWaypoints.TryGetValue(lockedRoute, out var pts))
                    roadRoute = pts;
            }
        }
        else
        {
            // COMMUTER SIDE
            foreach (var t in state.Todas.Where(t =>
                (_activeRoute == "ALL" || t.RouteName == _activeRoute) &&
                (_activeVehicleType == "ALL" || t.VehicleType == _activeVehicleType)))
            {
                pins.Add(new
                {
                    kind = "TODA", id = t.Id, lat = t.Lat, lng = t.Lng,
                    emoji = GetEmoji(t.VehicleType), topText = $"TODA • {t.ParkedInside}/{t.Capacity}",
                    labelColor = "#0F2954", borderColor = "#0F2954"
                });
            }

            foreach (var v in state.Vehicles.Where(v =>
                (_activeRoute == "ALL" || v.RouteName == _activeRoute) &&
                (_activeVehicleType == "ALL" || v.VehicleType == _activeVehicleType)))
            {
                bool full = v.Passengers >= v.Capacity;
                pins.Add(new
                {
                    kind = "VEHICLE", id = v.Id, lat = v.Lat, lng = v.Lng,
                    emoji = GetEmoji(v.VehicleType), topText = full ? "FULL" : $"{v.Passengers}/{v.Capacity}",
                    labelColor = full ? "#DC2626" : "#0F2954", borderColor = "#2563EB"
                });
            }

            // If Commuter tapped a vehicle, show ONLY its fixed route and follow it!
            if (_followingVehicleId.HasValue)
            {
                var followed = state.Vehicles.FirstOrDefault(v => v.Id == _followingVehicleId.Value);
                if (followed != null)
                {
                    followLat = followed.Lat;
                    followLng = followed.Lng;
                    if (state.RouteWaypoints.TryGetValue(followed.RouteName, out var fPts))
                        roadRoute = fPts;
                }
            }

            // Commuter Rent Status Banner & Rating Trigger
            if (state.ActiveRental != null)
            {
                _isRentSearching = state.ActiveRental.Status == "SEARCHING";
                var r = state.ActiveRental;
                if (r.Status == "COMPLETED")
                {
                    CommuterRentStatusBanner.IsVisible = false;
                    RateModalOverlay.IsVisible = true;
                }
                else
                {
                    CommuterRentStatusBanner.IsVisible = true;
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

                    if (!string.IsNullOrEmpty(r.DriverPlate))
                    {
                        var rentedVeh = state.Vehicles.FirstOrDefault(v => v.Plate == r.DriverPlate);
                        if (rentedVeh != null)
                        {
                            followLat = rentedVeh.Lat;
                            followLng = rentedVeh.Lng;
                            if (r.Status == "ONGOING" || r.Status == "ARRIVED")
                                moveUserDot = true;
                            if (r.Status == "ACCEPTED")
                            {
                                roadRoute = new[] { new[] { rentedVeh.Lat, rentedVeh.Lng }, new[] { r.PickupLat, r.PickupLng }, new[] { r.DropoffLat, r.DropoffLng } };
                                roadColor = "#2563EB";
                            }
                            else if (r.Status == "ONGOING")
                            {
                                roadRoute = new[] { new[] { rentedVeh.Lat, rentedVeh.Lng }, new[] { r.DropoffLat, r.DropoffLng } };
                                roadColor = "#047857";
                            }
                        }
                    }
                    pins.Add(new
                    {
                        kind = "STOP", id = r.Id + 9000, lat = r.DropoffLat, lng = r.DropoffLng,
                        emoji = "🏁", topText = r.DropoffLocation,
                        labelColor = "#047857", borderColor = "#047857", zIndex = 400
                    });
                }
            }
            else if (!_isRentSearching)
            {
                CommuterRentStatusBanner.IsVisible = false;
            }
        }

        var payloadJson = JsonSerializer.Serialize(new { pins, lockedPolyline = polyline, roadRoute, roadColor, followLat, followLng, moveUserDot });
        await EvalMapJsAsync($"renderLiveState({payloadJson})");

        FriendsCollection.ItemsSource = state.Friends.Select(f =>
            new FriendDisplayItem(
                f.FriendName,
                string.IsNullOrWhiteSpace(f.RidingVehiclePlate) ? "Offline" : $"Riding / Driving {f.RidingVehiclePlate}",
                f.RidingVehiclePlate ?? "")
        ).ToList();

        UpdateSelectedCard();
        }
        catch { }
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
            if (!_isDriver && _selectedKind == "VEHICLE")
            {
                _followingVehicleId = id;
                UnlockCameraChip.IsVisible = true;
                if (_latestState != null) _ = PushStateToMapAsync(_latestState);
            }
            UpdateSelectedCard();
        }
    }

    private void OnUnlockCameraTapped(object? sender, TappedEventArgs e)
    {
        _followingVehicleId = null;
        UnlockCameraChip.IsVisible = false;
        if (_latestState != null) _ = PushStateToMapAsync(_latestState);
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
            DetailSubtitleLabel.Text = $"Fixed Route: {v.RouteName}";
            DetailRightBadge.Text = full ? "FULL" : $"{v.Capacity - v.Passengers} seats left";
            DetailRightBadge.TextColor = full ? Color.FromArgb("#DC2626") : Color.FromArgb("#047857");
            DetailBottomLeft.Text = $"Occupancy: {v.Passengers}/{v.Capacity}";
            DetailBottomRight.Text = friend != null ? $"👋 {friend.FriendName} aboard" : "";
        }
    }

    private async void OnToggleDriverRideTapped(object? sender, TappedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_user.VehiclePlate)) return;
        _driverIsRiding = !_driverIsRiding;
        UpdateRideButtonUI();
        await _api.ToggleDriverRideAsync(_user.VehiclePlate, _driverIsRiding);
        var state = await _api.GetLiveStateAsync(_user.Email ?? "", _user.VehicleType);
        if (state != null)
        {
            _latestState = state;
            await PushStateToMapAsync(state);
        }
    }

    private void UpdateRideButtonUI()
    {
        DriverRideToggleBtn.BackgroundColor = _driverIsRiding ? Color.FromArgb("#DC2626") : Color.FromArgb("#047857");
        DriverRideToggleLabel.Text = _driverIsRiding ? "⏹ Stop Ride" : "▶ Start Ride";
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

    private async void SubmitRating(int stars)
    {
        RateModalOverlay.IsVisible = false;
        var rental = _latestState?.ActiveRental;
        if (rental != null)
        {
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

        if (LipaPlaces.TryGetValue(area, out var coords))
            await EvalMapJsAsync($"setUserLocation({coords.Lat}, {coords.Lng})");

        if (_latestState != null) await PushStateToMapAsync(_latestState);
    }

    private async void OnZoomInTapped(object? sender, TappedEventArgs e) => await EvalMapJsAsync("zoomBy(1)");
    private async void OnZoomOutTapped(object? sender, TappedEventArgs e) => await EvalMapJsAsync("zoomBy(-1)");
    private async void OnRecenterTapped(object? sender, TappedEventArgs e)
    {
        _followingVehicleId = null;
        UnlockCameraChip.IsVisible = false;
        string area = CommuterLocationLabel.Text;
        if (LipaPlaces.TryGetValue(area, out var coords))
            await EvalMapJsAsync($"setUserLocation({coords.Lat}, {coords.Lng})");
        else
            await EvalMapJsAsync("setUserLocation(13.9546, 121.1634)");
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
