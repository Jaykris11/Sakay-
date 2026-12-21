using SakaynectApp.Notify;
using SakaynectApp.Services;

namespace SakaynectApp.Pages;

/// <summary>
/// Everything for the optional notification / feedback layer lives in this file.
/// The rest of HomePage only calls InitNotify() once and NotifyTickAsync() after each poll.
/// </summary>
public partial class HomePage
{
    private NotifyApi? _nfyApi;
    private NotifyDetector? _nfyDetector;
    private NotifyState? _nfyState;
    private bool _nfyLoading;
    private DateTime _lastPresenceAt = DateTime.MinValue;
    private string? _lastBroadcastRoute;
    private string? _wavePlate;
    private bool _rateBusy;
    private DateTime _waveUntil = DateTime.MinValue;
    private string _waveTag = "";
    private bool _wavePulsing;

    private void InitNotify()
    {
        try
        {
            var n = NotifyService.Instance;
            n.Role = _isDriver ? NotifyRole.Driver : NotifyRole.Commuter;
            n.Host = NotifyHost;
            n.MapJs = EvalMapJsAsync;

            _nfyApi = new NotifyApi(_api.Http);
            _nfyDetector = new NotifyDetector(_user, _isDriver, MyPosition, SaveSeatAsync, JoinLobbyAsync, EvalMapJsAsync,
                PromptRateAsync, OpenReviewsAsync);

            _nfyLoading = true;
            NfyMasterSwitch.IsToggled = n.Enabled;
            NfySoundSwitch.IsToggled = n.SoundOn;
            NfyHapticSwitch.IsToggled = n.HapticOn;
            NfyVoiceSwitch.IsToggled = n.VoiceOn;
            NfyTrafficSwitch.IsToggled = TrafficLayerEnabled;
            _nfyLoading = false;
            UpdateTrafficButtonUi();

            KumpareBtn.IsVisible = _isDriver;
            RatingChip.IsVisible = _isDriver;
            ProfileRatingsCard.IsVisible = _isDriver;
        }
        catch { }
    }

    private (double lat, double lng)? MyPosition()
    {
        if (_isDriver) return null;
        var boarded = _latestState?.Vehicles.FirstOrDefault(v => string.Equals(v.Plate, _myBoardedPlate, StringComparison.OrdinalIgnoreCase));
        if (boarded != null) return (boarded.Lat, boarded.Lng);
        string area = AreaPicker.SelectedItem?.ToString() ?? "SM City Lipa";
        return LipaPlaces.TryGetValue(area, out var c) ? (c.Lat, c.Lng) : null;
    }

    private static string DestOf(string route)
    {
        int i = route.IndexOf('→');
        return i >= 0 ? route[(i + 1)..].Trim() : "Lipa";
    }

    private string DriverRouteKey => _user.LockedRoute ?? "";

    // ---------------------------------------------------------------- polling hook
    private async Task NotifyTickAsync(TransitStateResponse s)
    {
        try
        {
            if (_nfyApi == null || _nfyDetector == null) return;

            // commuter: keep the "I'm waiting here" beacon fresh (drivers on this route see the pin)
            if (!_isDriver && string.IsNullOrEmpty(s.MyBoardedPlate)) await PostPresenceAsync();

            var st = await _nfyApi.GetStateAsync(_user.Email ?? "", _isDriver ? "DRIVER" : "COMMUTER",
                _user.VehiclePlate ?? "", _isDriver ? DriverRouteKey : _activeRoute, _user.VehicleType ?? "");
            _nfyState = st;

            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                try
                {
                    string? watch = _selectedKind == "VEHICLE"
                        ? s.Vehicles.FirstOrDefault(v => v.Id == _selectedId)?.Plate : null;
                    await _nfyDetector.ProcessAsync(s, st, watch);
                    UpdateNotifyUi(s, st);
                }
                catch { }
            });
        }
        catch { }
    }

    private async Task PostPresenceAsync()
    {
        var pos = MyPosition();
        if (pos == null || _nfyApi == null) return;
        if ((DateTime.UtcNow - _lastPresenceAt).TotalSeconds < 15) return;
        _lastPresenceAt = DateTime.UtcNow;

        await _nfyApi.PostAsync("/api/notify/presence", new
        {
            email = _user.Email,
            name = _user.FullName ?? "Commuter",
            lat = pos.Value.lat,
            lng = pos.Value.lng,
            route = _activeRoute,
            dest = DestOf(_activeRoute),
            groupTag = _waveTag
        });

        if (_lastBroadcastRoute != _activeRoute)
        {
            _lastBroadcastRoute = _activeRoute;
            string who = _activeRoute == "ALL" ? "nearby" : $"nearby {DestOf(_activeRoute)}";
            NotifyService.Instance.Emit(NotifyEvent.BroadcastLocation, new NotifyPayload
            {
                Title = "You're visible to drivers",
                Body = $"Broadcasting your location to {who} drivers.",
                Key = _activeRoute,
                MapFx = $"fxBurst({pos.Value.lat.ToString(System.Globalization.CultureInfo.InvariantCulture)},{pos.Value.lng.ToString(System.Globalization.CultureInfo.InvariantCulture)},'#2563EB')"
            });
        }
    }

    // ---------------------------------------------------------------- UI refresh
    private void UpdateNotifyUi(TransitStateResponse s, NotifyState? st)
    {
        _ = PushTrafficLayerAsync(st);
        if (_isDriver)
        {
            UpdateShiftBar(st?.Shift);
            UpdateArkilaCard(st?.Lobby);
            RatingChipText.Text = st?.Reviews is { Count: > 0 } rb ? $"⭐ {rb.Avg:0.0} • {rb.Count}" : "⭐ No ratings yet";
            UpdateProfileRatings(st?.Reviews);
            return;
        }

        // ---- Wave beacon: the rides you can wave at change as vehicles move in and out of 250 m
        bool boarded = !string.IsNullOrEmpty(s.MyBoardedPlate);
        var pos = MyPosition();
        bool inRent = s.ActiveRental != null;
        var cands = inRent ? new List<(VehicleDto v, double d)>() : WaveCandidates(s);

        bool beacon = _wavePlate != null && _waveUntil > DateTime.UtcNow && !boarded;
        if (beacon)
        {
            var wv = s.Vehicles.FirstOrDefault(v => string.Equals(v.Plate, _wavePlate, StringComparison.OrdinalIgnoreCase));
            bool passed = wv == null || !wv.IsRiding || (pos != null && Geo.Meters(pos.Value.lat, pos.Value.lng, wv.Lat, wv.Lng) > 400);
            if (passed)
            {
                _waveUntil = DateTime.MinValue;
                beacon = false;
                NotifyService.Instance.Toast("That ride passed", "Wave again when the next one is close.");
            }
        }

        if (beacon)
        {
            WaveBtn.IsVisible = true;
            WaveBtn.BackgroundColor = Color.FromArgb("#D97706");
            WaveBtnText.Text = $"👋  Waving at {_wavePlate}...";
            if (!_wavePulsing) _ = PulseWaveAsync();
        }
        else
        {
            if (_wavePlate != null) { _wavePlate = null; _waveTag = ""; HapticPlayer.StopPulse(); }
            WaveBtn.BackgroundColor = Color.FromArgb("#F59E0B");
            if (cands.Count == 1)
            {
                WaveBtn.IsVisible = true;
                WaveBtnText.Text = $"👋  Wave at {cands[0].v.Plate} • {(int)cands[0].d} m";
            }
            else if (cands.Count > 1)
            {
                WaveBtn.IsVisible = true;
                WaveBtnText.Text = $"👋  Wave • {cands.Count} rides near you (nearest {(int)cands[0].d} m)";
            }
            else WaveBtn.IsVisible = false;
        }

        // ---- PARA PO (armed only while inside a moving vehicle)
        var mine = boarded ? s.Vehicles.FirstOrDefault(v => string.Equals(v.Plate, s.MyBoardedPlate, StringComparison.OrdinalIgnoreCase)) : null;
        ParaBtn.IsVisible = mine != null && mine.IsRiding;
        var mp = st?.MyPara;
        if (mp != null && mp.Status == "SENT" && mine != null && string.Equals(mp.Plate, mine.Plate, StringComparison.OrdinalIgnoreCase))
        {
            ParaBtn.BackgroundColor = Color.FromArgb("#0F2954");
            ParaBtnText.Text = mp.DistM > 0
                ? $"PARA PO SENT — Driver notified  •  {(int)mp.DistM} m to drop-off"
                : "PARA PO SENT — Driver notified";
        }
        else
        {
            ParaBtn.BackgroundColor = Color.FromArgb("#DC2626");
            ParaBtnText.Text = "🔔  PARA PO!";
        }

        UpdateArkilaCard(st?.Lobby);
    }

    private async Task PulseWaveAsync()
    {
        _wavePulsing = true;
        try
        {
            while (_wavePlate != null && _waveUntil > DateTime.UtcNow)
            {
                await WaveBtn.ScaleToAsync(1.07, 420, Easing.SinInOut);
                await WaveBtn.ScaleToAsync(1.0, 420, Easing.SinInOut);
            }
        }
        catch { }
        _wavePulsing = false;
        WaveBtn.Scale = 1;
    }

    private void UpdateShiftBar(ShiftDto? sh)
    {
        if (sh == null) { ShiftBarBox.IsVisible = false; return; }
        ShiftBarBox.IsVisible = true;
        double frac;
        string label, color, textColor;
        switch (sh.Stage)
        {
            case "KITA":
                frac = 1; color = "#10B981"; textColor = "#047857";
                label = "💚 KITA MODE"; ShiftAmountLabel.Text = $"+₱{sh.Earned - sh.BoundaryTarget} profit";
                break;
            case "BOUNDARY":
                frac = (double)(sh.Earned - sh.FuelTarget) / Math.Max(1, sh.BoundaryTarget - sh.FuelTarget);
                color = "#2563EB"; textColor = "#1D4ED8";
                label = "💼 BOUNDARY"; ShiftAmountLabel.Text = $"₱{sh.Earned} / ₱{sh.BoundaryTarget}";
                break;
            default:
                frac = (double)sh.Earned / Math.Max(1, sh.FuelTarget);
                color = "#F59E0B"; textColor = "#B45309";
                label = "⛽ KRUDO"; ShiftAmountLabel.Text = $"₱{sh.Earned} / ₱{sh.FuelTarget}";
                break;
        }
        ShiftStageLabel.Text = label;
        ShiftStageLabel.TextColor = Color.FromArgb(textColor);
        ShiftBarFill.Color = Color.FromArgb(color);
        double w = ShiftBarTrack.Width > 0 ? ShiftBarTrack.Width : 240;
        ShiftBarFill.WidthRequest = Math.Clamp(frac, 0, 1) * w;
    }

    private async void UpdateArkilaCard(LobbyDto? l)
    {
        if (l == null || (_isDriver && l.Members.Count < 2)) { ArkilaCard.IsVisible = false; return; }
        ArkilaCard.IsVisible = true;
        ArkilaRouteLabel.Text = $"{l.Pickup} → {l.Dropoff}";
        ArkilaMembersLabel.Text = string.Join("   ", l.Members.Select(m => (m.Paid ? "✅ " : "⏳ ") + m.Name + (m.Host ? " (host)" : "")));
        ArkilaSettledLabel.Text = $"{l.Settled}/{l.Members.Count} settled";
        ArkilaProgress.Progress = l.Members.Count == 0 ? 0 : (double)l.Settled / l.Members.Count;

        var me = l.Members.FirstOrDefault(m => string.Equals(m.Email, _user.Email, StringComparison.OrdinalIgnoreCase));
        ArkilaPaidBtn.IsVisible = !_isDriver && me != null && !me.Paid;
        ArkilaLeaveBtn.IsVisible = !_isDriver && me != null && !me.Host;
        ArkilaReadyBanner.IsVisible = l.Ready;

        string price = $"₱{l.PerHead}";
        if (ArkilaPerHeadLabel.Text != price)
        {
            // flip animation when the per-head price changes
            try
            {
                await ArkilaPerHeadLabel.RotateXToAsync(90, 130);
                ArkilaPerHeadLabel.Text = price;
                await ArkilaPerHeadLabel.RotateXToAsync(0, 130);
            }
            catch { ArkilaPerHeadLabel.Text = price; }
        }
    }

    // ---------------------------------------------------------------- actions
    /// <summary>Riding vehicles within 250 m that still have seats and match the commuter's route/type filter, nearest first.</summary>
    private List<(VehicleDto v, double d)> WaveCandidates(TransitStateResponse s)
    {
        var res = new List<(VehicleDto v, double d)>();
        var pos = MyPosition();
        if (pos == null || !string.IsNullOrEmpty(s.MyBoardedPlate)) return res;
        foreach (var v in s.Vehicles)
        {
            if (!v.IsRiding || v.Passengers >= v.Capacity) continue;
            if (_activeRoute != "ALL" && v.RouteName != _activeRoute) continue;
            if (_activeVehicleType != "ALL" && v.VehicleType != _activeVehicleType) continue;
            double d = Geo.Meters(pos.Value.lat, pos.Value.lng, v.Lat, v.Lng);
            if (d <= 250) res.Add((v, d));
        }
        return res.OrderBy(x => x.d).ToList();
    }

    private static string TypeName(string type) => type switch { "BUS" => "City Bus", "TRICYCLE" => "Tricycle", _ => "Jeepney" };
    private static string TypeEmoji(string type) => type switch { "BUS" => "🚌", "TRICYCLE" => "🛺", _ => "🚐" };
    private static string TypeColor(string type) => type switch { "BUS" => "#047857", "TRICYCLE" => "#D97706", _ => "#1D4ED8" };

    private async void OnWaveTapped(object? sender, TappedEventArgs e)
    {
        try
        {
            if (_nfyApi == null || _latestState == null || string.IsNullOrEmpty(_user.Email)) return;
            if (_wavePlate != null && _waveUntil > DateTime.UtcNow) return;     // already waving

            // build the list from the CURRENT positions, so the sheet always matches what is really near you
            var cands = WaveCandidates(_latestState);
            if (cands.Count == 0)
            {
                NotifyService.Instance.Toast("No ride within 250 m", "The Wave button works when a jeep is close and has seats.");
                return;
            }

            var items = cands.Take(6).Select(c => new PickItem(
                c.v.Plate, TypeEmoji(c.v.VehicleType), $"{TypeName(c.v.VehicleType)} • {c.v.Plate}",
                $"{c.v.RouteName} • {c.v.Capacity - c.v.Passengers} seats left", TypeColor(c.v.VehicleType), $"{(int)c.d} m")).ToList();

            var pick = await SheetHost.PickAsync("Wave at a ride", $"{cands.Count} nearby — tap the one you want to stop",
                items, new[] { "Just me", "With group", "With luggage" }, "I'M WAVING WITH:");
            if (pick == null) return;

            string plate = pick.Id;
            _waveTag = pick.Chip == "With group" ? "Group" : (pick.Chip == "With luggage" ? "Luggage" : "");

            var pos = MyPosition();
            if (pos == null) return;
            _lastPresenceAt = DateTime.MinValue;
            await PostPresenceAsync();
            bool ok = await _nfyApi.PostAsync("/api/notify/wave", new { email = _user.Email, plate });
            if (!ok) { NotifyService.Instance.Toast("Couldn't wave", "Check your connection and try again.", error: true); return; }

            _wavePlate = plate;
            _waveUntil = DateTime.UtcNow.AddSeconds(20);
            NotifyService.Instance.Emit(NotifyEvent.WaveSent, new NotifyPayload
            {
                Title = $"Waving at {plate}...",
                Body = "The driver sees your pin flashing.",
                Key = plate,
                MapFx = $"fxBurst({pos.Value.lat.ToString(System.Globalization.CultureInfo.InvariantCulture)},{pos.Value.lng.ToString(System.Globalization.CultureInfo.InvariantCulture)},'#F59E0B')"
            });
            HapticPlayer.StartPulse(TimeSpan.FromSeconds(20));
            if (_latestState != null) UpdateNotifyUi(_latestState, _nfyState);
        }
        catch { }
    }

    private async void OnParaTapped(object? sender, TappedEventArgs e)
    {
        try
        {
            var plate = _myBoardedPlate;
            if (_nfyApi == null || plate == null || string.IsNullOrEmpty(_user.Email)) return;
            if (_nfyState?.MyPara is { Status: "SENT" }) return;                 // already sent

            bool ok = await _nfyApi.PostAsync("/api/notify/para", new { email = _user.Email, name = _user.FullName ?? "Passenger", plate });
            if (!ok) { NotifyService.Instance.Toast("Para Po failed", "Try again in a moment.", error: true); return; }

            NotifyService.Instance.Emit(NotifyEvent.ParaSent, new NotifyPayload
            {
                Title = "PARA PO SENT",
                Body = "Driver notified — get ready to step down.",
                Key = plate
            });
            ParaBtn.BackgroundColor = Color.FromArgb("#0F2954");
            ParaBtnText.Text = "PARA PO SENT — Driver notified";
        }
        catch { }
    }

    private async void OnKumpareTapped(object? sender, TappedEventArgs e)
    {
        try
        {
            if (_nfyApi == null || string.IsNullOrEmpty(_user.VehiclePlate)) return;
            var items = new List<PickItem>
            {
                new("Traffic sa SM", "🚦", "Traffic sa SM", "Heavy traffic ahead", "#DC2626"),
                new("Puno na dito", "🚌", "Puno na dito", "My vehicle is full", "#B45309"),
                new("Checkpoint ahead", "🚧", "Checkpoint ahead", "Police / LTO checkpoint", "#7C3AED"),
                new("Maluwag pa", "🟢", "Maluwag pa", "Still have seats", "#047857"),
                new("Madulas ang kalsada", "⚠️", "Madulas ang kalsada", "Slippery road", "#D97706")
            };
            var pick = await SheetHost.PickAsync("📻 Kumpare ping", "Send a quick alert to drivers on your route", items);
            if (pick == null) return;
            string choice = pick.Id;
            bool ok = await _nfyApi.PostAsync("/api/notify/kumpare", new
            {
                email = _user.Email, name = _user.FullName ?? "Kumpare", plate = _user.VehiclePlate, route = DriverRouteKey, preset = choice
            });
            if (ok) NotifyService.Instance.Emit(NotifyEvent.KumpareSent, new NotifyPayload { Title = "Kumpare ping sent", Body = choice, Key = choice });
            else NotifyService.Instance.Toast("Ping failed", "Try again.", error: true);
        }
        catch { }
    }

    // ---------------------------------------------------------------- ratings
    /// <summary>Called by the detector when the commuter gets off a vehicle.</summary>
    private async Task PromptRateAsync(string plate)
    {
        try
        {
            if (_rateBusy || _nfyApi == null || string.IsNullOrEmpty(_user.Email)) return;
            _rateBusy = true;
            await Task.Delay(1500);                                   // let the "Salamat sa byahe" banner show first

            var v = _latestState?.Vehicles.FirstOrDefault(x => string.Equals(x.Plate, plate, StringComparison.OrdinalIgnoreCase));
            string label = v != null ? TypeName(v.VehicleType) : "your ride";

            RateResult? res = await MainThread.InvokeOnMainThreadAsync(() => RateHost.ShowAsync(label, plate));
            if (res == null) return;

            bool ok = await _nfyApi.PostAsync("/api/notify/review", new
            {
                email = _user.Email, name = _user.FullName ?? "Commuter", plate, stars = res.Stars, tags = res.Tags, comment = res.Comment
            });
            if (ok) NotifyService.Instance.Toast("Salamat sa feedback! ⭐", $"You gave {plate} {res.Stars} star{(res.Stars > 1 ? "s" : "")}.");
            else NotifyService.Instance.Toast("Couldn't send rating", "Please try again later.", error: true);
        }
        catch { }
        finally { _rateBusy = false; }
    }

    // ---- driver profile: average + latest reviews ----
    private DateTime _profileReviewsAt = DateTime.MinValue;
    private long _profileReviewsSig = -1;

    private static string StarsText(double avg) { int n = (int)Math.Round(avg); return new string('★', n) + new string('☆', 5 - n); }

    private void UpdateProfileRatings(ReviewBrief? b)
    {
        ProfileAvgLabel.Text = b == null || b.Count == 0 ? "0.0" : b.Avg.ToString("0.0");
        ProfileStarsLabel.Text = b == null || b.Count == 0 ? "☆☆☆☆☆" : StarsText(b.Avg);
        ProfileCountLabel.Text = b == null || b.Count == 0 ? "No ratings yet" : $"{b.Count} rating{(b.Count == 1 ? "" : "s")} from commuters";

        // refetch the list when a new review arrived (or every 30 s)
        long sig = b == null ? 0 : b.LatestId * 1000 + b.Count;
        if (sig != _profileReviewsSig || (DateTime.UtcNow - _profileReviewsAt).TotalSeconds > 30)
        {
            _profileReviewsSig = sig;
            _profileReviewsAt = DateTime.UtcNow;
            _ = RefreshProfileReviewsAsync();
        }
    }

    private async Task RefreshProfileReviewsAsync()
    {
        try
        {
            if (_nfyApi == null || string.IsNullOrEmpty(_user.VehiclePlate)) return;
            var data = await _nfyApi.GetReviewsAsync(_user.VehiclePlate!);
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                ProfileReviewList.Children.Clear();
                if (data == null || data.Reviews.Count == 0) return;
                foreach (var rv in data.Reviews.Take(3))
                {
                    var stack = new VerticalStackLayout { Spacing = 2 };
                    stack.Add(new Label { Text = $"{rv.Name}  {StarsText(rv.Stars)}", FontSize = 12, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#0F2954") });
                    stack.Add(new Label
                    {
                        Text = string.IsNullOrWhiteSpace(rv.Comment) ? (rv.Tags.Count > 0 ? string.Join(" • ", rv.Tags) : "No comment") : $"“{rv.Comment}”",
                        FontSize = 11, TextColor = Color.FromArgb("#475569"), MaxLines = 2, LineBreakMode = LineBreakMode.TailTruncation
                    });
                    ProfileReviewList.Add(new Border
                    {
                        Content = stack, BackgroundColor = Color.FromArgb("#F8FAFC"), StrokeThickness = 0, Padding = new Thickness(10, 7),
                        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(12) }
                    });
                }
            });
        }
        catch { }
    }

    private async Task OpenReviewsAsync()
    {
        try
        {
            if (_nfyApi == null || string.IsNullOrEmpty(_user.VehiclePlate)) return;
            await MainThread.InvokeOnMainThreadAsync(() => ReviewsHost.ShowAsync(_user.VehiclePlate!, () => _nfyApi.GetReviewsAsync(_user.VehiclePlate!)));
        }
        catch { }
    }

    private async void OnRatingsChipTapped(object? sender, TappedEventArgs e) => await OpenReviewsAsync();

    private async Task SaveSeatAsync(string friendEmail, string friendName, string plate)
    {
        if (_nfyApi == null) return;
        bool ok = await _nfyApi.PostAsync("/api/notify/seat/hold", new
        {
            byEmail = _user.Email, byName = _user.FullName ?? "A friend", forEmail = friendEmail, forName = friendName, plate
        });
        if (!ok) { NotifyService.Instance.Toast("Couldn't hold the seat", "", error: true); return; }

        long until = Environment.TickCount64 + 180_000;
        NotifyService.Instance.Emit(NotifyEvent.SeatHoldPlaced, new NotifyPayload
        {
            Title = $"Seat held for {friendName}",
            Body = $"{plate} • 3:00",
            Key = friendEmail,
            LiveBody = () =>
            {
                long left = until - Environment.TickCount64;
                if (left <= 0) return null;
                var t = TimeSpan.FromMilliseconds(left);
                return $"{plate} • {(int)t.TotalMinutes}:{t.Seconds:00} left";
            }
        });
    }

    private async Task JoinLobbyAsync(long rentalId)
    {
        if (_nfyApi == null) return;
        bool ok = await _nfyApi.PostAsync("/api/notify/arkila/join", new { rentalId, email = _user.Email, name = _user.FullName ?? "Friend" });
        NotifyService.Instance.Toast(ok ? "You joined the Arkila lobby" : "Couldn't join", ok ? "Fare is split among all members." : "It may be full or already started.", !ok);
        if (_latestState != null) await NotifyTickAsync(_latestState);
    }

    private async void OnArkilaPaidTapped(object? sender, TappedEventArgs e)
    {
        var l = _nfyState?.Lobby;
        if (_nfyApi == null || l == null) return;
        bool ok = await _nfyApi.PostAsync("/api/notify/arkila/paid", new { rentalId = l.RentalId, email = _user.Email, name = _user.FullName });
        if (!ok) NotifyService.Instance.Toast("Couldn't update payment", "", error: true);
        if (_latestState != null) await NotifyTickAsync(_latestState);
    }

    private async void OnArkilaLeaveTapped(object? sender, TappedEventArgs e)
    {
        var l = _nfyState?.Lobby;
        if (_nfyApi == null || l == null) return;
        await _nfyApi.PostAsync("/api/notify/arkila/leave", new { rentalId = l.RentalId, email = _user.Email, name = _user.FullName });
        NotifyService.Instance.Toast("You left the Arkila lobby");
        if (_latestState != null) await NotifyTickAsync(_latestState);
    }

    private void OnNotifySettingToggled(object? sender, ToggledEventArgs e)
    {
        if (_nfyLoading) return;
        var n = NotifyService.Instance;
        n.Enabled = NfyMasterSwitch.IsToggled;
        n.SoundOn = NfySoundSwitch.IsToggled;
        n.HapticOn = NfyHapticSwitch.IsToggled;
        n.VoiceOn = NfyVoiceSwitch.IsToggled;
        if (n.Enabled) n.Toast("Alerts on", "Banners, sounds and vibration are active.");
    }

    private bool TrafficLayerEnabled
    {
        get => Preferences.Get("sakay_traffic_layer", false);
        set => Preferences.Set("sakay_traffic_layer", value);
    }

    private void UpdateTrafficButtonUi()
    {
        bool on = TrafficLayerEnabled;
        TrafficToggleBtn.BackgroundColor = on ? Color.FromArgb("#FEF3C7") : Colors.White;
        TrafficToggleBtn.Stroke = on ? Color.FromArgb("#F59E0B") : Color.FromArgb("#CBD5E1");
    }

    private async Task PushTrafficLayerAsync(NotifyState? st)
    {
        try
        {
            if (!TrafficLayerEnabled)
            {
                await EvalMapJsAsync("setTrafficLayer(false, [])");
                return;
            }
            var segs = st?.Traffic ?? new List<TrafficSegmentDto>();
            string json = System.Text.Json.JsonSerializer.Serialize(segs, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
            await EvalMapJsAsync($"setTrafficLayer(true, {json})");
        }
        catch { }
    }

    private async void OnToggleTrafficTapped(object? sender, TappedEventArgs e)
    {
        TrafficLayerEnabled = !TrafficLayerEnabled;
        _nfyLoading = true;
        NfyTrafficSwitch.IsToggled = TrafficLayerEnabled;
        _nfyLoading = false;
        UpdateTrafficButtonUi();
        await PushTrafficLayerAsync(_nfyState);
        NotifyService.Instance.Toast(
            TrafficLayerEnabled ? "Area traffic layer on" : "Area traffic layer off",
            TrafficLayerEnabled ? "Showing estimated Lipa corridor traffic." : "Map traffic overlay hidden.");
    }

    private async void OnTrafficSwitchToggled(object? sender, ToggledEventArgs e)
    {
        if (_nfyLoading) return;
        TrafficLayerEnabled = e.Value;
        UpdateTrafficButtonUi();
        await PushTrafficLayerAsync(_nfyState);
    }
}
