using System.Net;
using System.Text.Json;
using SakaynectApp.Services;

namespace SakaynectApp.Notify;

/// <summary>
/// Watches the live state (transit + notify) and turns CHANGES into events.
/// HomePage only calls ProcessAsync once per poll; all trigger rules live here.
/// The very first pass just records a baseline so old events are never replayed.
/// </summary>
public sealed class NotifyDetector
{
    private readonly NotifyService _n = NotifyService.Instance;
    private readonly AuthResponse _user;
    private readonly bool _driver;
    private readonly Func<(double lat, double lng)?> _myPos;
    private readonly Func<string, string, string, Task> _saveSeat;     // friendEmail, friendName, plate
    private readonly Func<long, Task> _joinLobby;
    private readonly Func<string, Task> _mapJs;
    private readonly Func<string, Task> _promptRate;
    private readonly Func<Task> _openReviews;
    private long _prevReviewId;

    private bool _init;
    // driver
    private bool? _prevRiding;
    private int? _prevPass;
    private int _prevBoardSeq;
    private string? _prevStage;
    private long _prevPendingRent;
    private readonly HashSet<string> _seenWaiting = new(), _seenWaves = new(), _seenHotspots = new();
    private readonly HashSet<long> _seenParas = new(), _seenPings = new(), _seenHoldsDriver = new();
    // commuter
    private string? _prevBoarded;
    private long _prevParaId;
    private string? _prevParaStatus;
    private readonly Dictionary<string, string?> _prevFriendPlate = new();
    private readonly Dictionary<string, string> _prevSeatLevel = new();
    private readonly HashSet<long> _seenHoldsForMe = new(), _seenInvites = new();
    private readonly Dictionary<long, HoldDto> _involvedHolds = new();
    // both
    private long _prevRentId;
    private string? _prevRentStatus;
    private long _lobbyId;
    private HashSet<string> _lobbyMembers = new(), _lobbyPaid = new();
    private int _lobbySettled;
    private bool _lobbyReady;
    private string _lastFx = "";
    private long _clockOffsetMs;
    private readonly HashSet<string> _seenHabitual = new();

    public NotifyDetector(AuthResponse user, bool isDriver, Func<(double lat, double lng)?> myPos,
        Func<string, string, string, Task> saveSeat, Func<long, Task> joinLobby, Func<string, Task> mapJs,
        Func<string, Task> promptRate, Func<Task> openReviews)
    {
        _user = user; _driver = isDriver; _myPos = myPos; _saveSeat = saveSeat; _joinLobby = joinLobby; _mapJs = mapJs;
        _promptRate = promptRate; _openReviews = openReviews;
    }

    private static NotifyPayload P(string title, string body = "", string? key = null) => new() { Title = title, Body = body, Key = key };
    private static string F(double v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static string Burst(double lat, double lng, string color) => $"fxBurst({F(lat)},{F(lng)},'{color}')";

    public async Task ProcessAsync(TransitStateResponse s, NotifyState? n, string? watchPlate)
    {
        bool first = !_init;
        _init = true;
        if (n != null) _clockOffsetMs = n.NowMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        try
        {
            if (_driver) DriverPass(s, n, first); else CommuterPass(s, n, first, watchPlate);
            LobbyPass(n, first);
            RentalPass(s, first);
            HabitualTrafficPass(n, first);
            await PushFxAsync(n);
        }
        catch { }
    }

    // ======================= DRIVER =======================
    private void DriverPass(TransitStateResponse s, NotifyState? n, bool first)
    {
        var mine = s.Vehicles.FirstOrDefault(v => string.Equals(v.Plate, _user.VehiclePlate, StringComparison.OrdinalIgnoreCase));
        if (mine != null)
        {
            if (!first && _prevRiding.HasValue && _prevRiding != mine.IsRiding)
            {
                if (mine.IsRiding) _n.Emit(NotifyEvent.RideStarted, P("Ride started", "Hanap tayo ng pasahero! Drive safe."));
                else _n.Emit(NotifyEvent.RideStopped, P("Ride stopped", "Pahinga muna. Salamat sa byahe!"));
            }
            _prevRiding = mine.IsRiding;

            if (!first && _prevPass.HasValue && mine.Passengers < _prevPass.Value)
                _n.Emit(NotifyEvent.PassengerDropped, P($"{mine.Passengers}/{mine.Capacity} seats", "A passenger got off", "drop"));
            _prevPass = mine.Passengers;
        }

        // passenger boarded -> coin chime (the existing green card already shows the visual, so Banner=false in the matrix)
        if (first) _prevBoardSeq = s.BoardEvent?.Seq ?? 0;
        else if (s.BoardEvent != null && s.BoardEvent.Seq > _prevBoardSeq)
        {
            _prevBoardSeq = s.BoardEvent.Seq;
            _n.Emit(NotifyEvent.PassengerBoarded, P($"+₱{s.BoardEvent.Earned}", $"{s.BoardEvent.Count} boarded", s.BoardEvent.Seq.ToString()));
        }

        if (s.ActiveRental == null && s.PendingRentRequest != null)
        {
            var r = s.PendingRentRequest;
            if (!first && r.Id != _prevPendingRent)
                _n.Emit(NotifyEvent.RentRequest, P($"Rent request • {r.PassengerCount} pax", $"{r.PickupLocation} → {r.DropoffLocation} (₱{r.FareAmount})", r.Id.ToString()));
            _prevPendingRent = r.Id;
        }

        if (n == null) return;

        // a commuter rated my vehicle
        if (n.Reviews != null)
        {
            if (first) _prevReviewId = n.Reviews.LatestId;
            else if (n.Reviews.LatestId > _prevReviewId)
            {
                _prevReviewId = n.Reviews.LatestId;
                string comment = string.IsNullOrWhiteSpace(n.Reviews.LatestComment) ? "No comment" : $"“{n.Reviews.LatestComment}”";
                if (comment.Length > 90) comment = comment[..87] + "...";
                var pl = P($"New {n.Reviews.LatestStars}★ rating from {n.Reviews.LatestName}", comment, n.Reviews.LatestId.ToString());
                pl.ActionLabel = "View";
                pl.Action = _openReviews;
                _n.Emit(NotifyEvent.RatingReceived, pl);
            }
        }

        // Krudo -> Boundary -> KITA
        if (n.Shift != null)
        {
            var st = n.Shift.Stage;
            if (!first && _prevStage != null && st != _prevStage)
            {
                if (st == "KITA") _n.Emit(NotifyEvent.BoundaryCovered, P("Boundary Covered!", "You are now in KITA MODE."));
                else if (st == "BOUNDARY") _n.Emit(NotifyEvent.FuelCovered, P("Krudo covered ✓", $"Boundary na ang next — ₱{n.Shift.BoundaryTarget - n.Shift.Earned} to go"));
            }
            _prevStage = st;
        }

        // commuters appearing on my route (merged into one banner when several show up together)
        var current = n.Waiting.Select(w => w.Email).ToHashSet();
        foreach (var w in n.Waiting)
        {
            if (_seenWaiting.Add(w.Email) && !first)
            {
                _n.Emit(NotifyEvent.CommuterNearby, new NotifyPayload
                {
                    Title = "Commuter waiting",
                    Body = $"{w.Name} is waiting on your route",
                    Key = "c",
                    Plural = c => $"{c} commuters waiting on your route",
                    MapFx = Burst(w.Lat, w.Lng, "#2563EB")
                });
            }
        }
        _seenWaiting.RemoveWhere(e => !current.Contains(e));

        // Abang Hotspot: 3+ commuters inside 30 m
        foreach (var c in Clusters(n.Waiting))
        {
            if (_seenHotspots.Add(c.Seed) && !first)
                _n.Emit(NotifyEvent.AbangHotspot, new NotifyPayload
                {
                    Title = "Abang Hotspot",
                    Body = $"{c.Count} waiting → {(string.IsNullOrWhiteSpace(c.Dest) ? "your route" : c.Dest)}",
                    Key = c.Seed,
                    MapFx = Burst(c.Lat, c.Lng, "#F59E0B")
                });
        }
        var liveSeeds = Clusters(n.Waiting).Select(c => c.Seed).ToHashSet();
        _seenHotspots.RemoveWhere(k => !liveSeeds.Contains(k));

        foreach (var w in n.Waves)
        {
            string k = $"{w.Email}:{w.Ts}";
            if (_seenWaves.Add(k) && !first)
            {
                string tag = string.IsNullOrWhiteSpace(w.Tag) ? "" : $" • {w.Tag}";
                _n.Emit(NotifyEvent.WaveReceived, new NotifyPayload
                {
                    Title = "Passenger waving!",
                    Body = $"{w.Name} • {(int)Math.Round(w.DistM / 10.0) * 10} m ahead{tag}",
                    Key = k,
                    MapFx = Burst(w.Lat, w.Lng, "#F59E0B")
                });
            }
        }

        foreach (var p in n.Paras)
        {
            if (_seenParas.Add(p.Id) && !first)
            {
                int m = (int)(Math.Round((p.DistM > 0 ? p.DistM : 200) / 10.0) * 10);
                _n.Emit(NotifyEvent.ParaReceived, new NotifyPayload
                {
                    Title = "PARA PO!",
                    Body = $"{p.Name} gets off at the next corner — {m} m",
                    Key = p.Id.ToString(),
                    VoiceText = $"May bababa sa susunod na kanto, {m} metro",
                    MapFx = Burst(p.DropLat, p.DropLng, "#DC2626")
                });
            }
        }

        foreach (var k in n.Kumpare)
        {
            if (_seenPings.Add(k.Id) && !first)
                _n.Emit(NotifyEvent.KumpareReceived, new NotifyPayload
                {
                    Title = $"{k.FromName}: {k.Preset}",
                    Body = $"Kumpare on {k.Plate}",
                    Key = k.Id.ToString(),
                    MapFx = $"fxBubble({F(k.Lat)},{F(k.Lng)},{JsonSerializer.Serialize(k.Preset)},6500)"
                });
        }

        foreach (var h in n.Holds)
        {
            if (_seenHoldsDriver.Add(h.Id) && !first)
                _n.Emit(NotifyEvent.SeatHeld, P("1 seat held", "For an incoming passenger", h.Id.ToString()));
        }
    }

    // ======================= COMMUTER =======================
    private void CommuterPass(TransitStateResponse s, NotifyState? n, bool first, string? watchPlate)
    {
        string? boarded = s.MyBoardedPlate;
        if (!first && _prevBoarded != null && boarded == null)
        {
            // just got off (Para Po, "Get off", or the trip ended) -> ask for a rating
            string gotOffFrom = _prevBoarded;
            _n.Emit(NotifyEvent.RateRide, P("Rate your ride", gotOffFrom, gotOffFrom));
            _ = _promptRate(gotOffFrom);
        }
        if (!first && boarded != null && _prevBoarded != boarded)
            _n.Emit(NotifyEvent.Boarded, P($"You're inside {boarded}", "Ingat sa byahe! Tap PARA PO near your stop.", boarded));
        _prevBoarded = boarded;

        CheckSeats(s, boarded ?? watchPlate);

        var mp = n?.MyPara;
        if (mp != null)
        {
            if (!first && _prevParaId == mp.Id && _prevParaStatus == "SENT" && mp.Status == "DROPPED")
                _n.Emit(NotifyEvent.ParaDropped, P("Salamat sa byahe!", $"You got off {mp.Plate}. Ingat sa susunod!", mp.Id.ToString()));
            _prevParaId = mp.Id;
            _prevParaStatus = mp.Status;
        }

        // friends who hop on a vehicle
        var pos = _myPos();
        foreach (var f in s.FriendLocations)
        {
            if (!string.Equals(f.Role, "COMMUTER", StringComparison.OrdinalIgnoreCase)) continue;
            _prevFriendPlate.TryGetValue(f.FriendEmail, out var prev);
            _prevFriendPlate[f.FriendEmail] = f.Plate;
            if (first || f.Plate == null || f.Plate == prev) continue;

            bool same = boarded != null && string.Equals(boarded, f.Plate, StringComparison.OrdinalIgnoreCase);
            if (same)
            {
                _n.Emit(NotifyEvent.FriendSameVehicle, P($"{f.FriendName} hopped on your vehicle!", $"Sabay tayo sa {f.Plate} 🎉", f.FriendEmail));
                continue;
            }

            string where = "";
            if (pos != null && f.Lat.HasValue && f.Lng.HasValue)
            {
                double d = Geo.Meters(pos.Value.lat, pos.Value.lng, f.Lat.Value, f.Lng.Value);
                int blocks = (int)Math.Round(d / 100.0);
                where = blocks <= 0 ? " — right behind you" : $" — {blocks} block{(blocks > 1 ? "s" : "")} away";
            }
            var payload = P($"{f.FriendName} is riding {f.Plate}", $"Sabay tayo!{where}", f.FriendEmail);
            if (boarded != null)
            {
                string email = f.FriendEmail, name = f.FriendName, plate = boarded;
                payload.ActionLabel = "Save a Seat";
                payload.Action = () => _saveSeat(email, name, plate);
            }
            _n.Emit(NotifyEvent.FriendRiding, payload);
        }

        if (n == null) return;

        if (pos != null)
        {
            foreach (var fw in n.FriendsWaiting)
                if (Geo.Meters(pos.Value.lat, pos.Value.lng, fw.Lat, fw.Lng) <= 80)
                    _n.Emit(NotifyEvent.FriendWaiting, P($"{fw.Name} is waiting nearby", "Same spot — sabay na kayo!", fw.Email));
        }

        // seats held for me
        foreach (var h in n.Holds.Where(h => string.Equals(h.ForEmail, _user.Email, StringComparison.OrdinalIgnoreCase)))
        {
            if (_seenHoldsForMe.Add(h.Id) && !first)
            {
                long offset = _clockOffsetMs;
                long expires = h.ExpiresMs;
                var p = P($"{h.ByName} saved you a seat!", $"{h.Plate} • 3:00", h.Id.ToString());
                p.LiveBody = () =>
                {
                    long left = expires - (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + offset);
                    if (left <= 0) return null;
                    var t = TimeSpan.FromMilliseconds(left);
                    return $"{h.Plate} • held for {(int)t.TotalMinutes}:{t.Seconds:00}";
                };
                _n.Emit(NotifyEvent.SeatHeldForMe, p);
            }
        }

        // holds that vanished without the friend boarding = expired
        var mineNow = n.Holds.Where(h => string.Equals(h.ForEmail, _user.Email, StringComparison.OrdinalIgnoreCase)
                                       || string.Equals(h.ByEmail, _user.Email, StringComparison.OrdinalIgnoreCase)).ToDictionary(h => h.Id);
        foreach (var old in _involvedHolds.Values.ToList())
        {
            if (mineNow.ContainsKey(old.Id)) continue;
            bool timedOut = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + _clockOffsetMs >= old.ExpiresMs - 2500;
            if (timedOut) _n.Emit(NotifyEvent.SeatHoldExpired, P("Seat hold expired", $"{old.Plate} seat was released", old.Id.ToString()));
        }
        _involvedHolds.Clear();
        foreach (var kv in mineNow) _involvedHolds[kv.Key] = kv.Value;

        // Arkila invites from friends
        foreach (var inv in n.Invites)
        {
            if (_seenInvites.Add(inv.RentalId))
            {
                long id = inv.RentalId;
                var p = P($"{inv.HostName} started an Arkila", $"{inv.Pickup} → {inv.Dropoff} • ₱{inv.PerHead}/head", id.ToString());
                p.ActionLabel = "Join";
                p.Action = () => _joinLobby(id);
                _n.Emit(NotifyEvent.ArkilaInvite, p);
            }
        }
    }

    private void CheckSeats(TransitStateResponse s, string? plate)
    {
        if (string.IsNullOrEmpty(plate)) return;
        var v = s.Vehicles.FirstOrDefault(x => string.Equals(x.Plate, plate, StringComparison.OrdinalIgnoreCase));
        if (v == null) return;
        int left = v.Capacity - v.Passengers;
        string level = left <= 0 ? "FULL" : (left <= 2 ? "LOW" : "OK");
        _prevSeatLevel.TryGetValue(plate, out var prev);
        _prevSeatLevel[plate] = level;
        if (prev == null || prev == level) return;
        if (level == "FULL")
            _n.Emit(NotifyEvent.SeatsLow, new NotifyPayload { Title = $"PUNO na ang {plate}", Body = "No seats left", Key = plate + "F", Accent = "#DC2626" });
        else if (level == "LOW")
            _n.Emit(NotifyEvent.SeatsLow, new NotifyPayload { Title = $"{left} seat{(left > 1 ? "s" : "")} left on {plate}", Body = "Malapit nang mapuno", Key = plate + "L", Accent = "#F97316" });
    }

    // ======================= BOTH =======================
    private void RentalPass(TransitStateResponse s, bool first)
    {
        var r = s.ActiveRental;
        if (r == null) { _prevRentId = 0; _prevRentStatus = null; return; }
        if (!first && !_driver && _prevRentId == r.Id && _prevRentStatus != r.Status)
        {
            switch (r.Status)
            {
                case "ACCEPTED": _n.Emit(NotifyEvent.RentAccepted, P($"{r.DriverPlate} accepted your rent", $"Papunta na sa {r.PickupLocation}", r.Id.ToString())); break;
                case "ONGOING": _n.Emit(NotifyEvent.RentStarted, P("Trip started", $"Papunta na sa {r.DropoffLocation}", r.Id.ToString())); break;
                case "ARRIVED": _n.Emit(NotifyEvent.RentArrived, P("You have arrived!", r.DropoffLocation, r.Id.ToString())); break;
            }
        }
        _prevRentId = r.Id;
        _prevRentStatus = r.Status;
    }

    private void LobbyPass(NotifyState? n, bool first)
    {
        var l = n?.Lobby;
        if (l == null) { _lobbyId = 0; _lobbyMembers = new(); _lobbyPaid = new(); _lobbyReady = false; _lobbySettled = 0; return; }

        var members = l.Members.Select(m => m.Email).ToHashSet();
        var paid = l.Members.Where(m => m.Paid).Select(m => m.Email).ToHashSet();

        if (l.RentalId != _lobbyId)
        {
            _lobbyId = l.RentalId;   // new lobby: record a baseline only
        }
        else if (!first)
        {
            foreach (var m in l.Members.Where(m => !_lobbyMembers.Contains(m.Email) && !SameUser(m.Email)))
                _n.Emit(NotifyEvent.ArkilaJoined, P($"{m.Name} joined the Arkila lobby", $"Fare updated to ₱{l.PerHead}/head", m.Email));
            foreach (var email in _lobbyMembers.Where(e => !members.Contains(e) && !SameUser(e)))
                _n.Emit(NotifyEvent.ArkilaLeft, P("Someone left the Arkila lobby", $"Fare updated to ₱{l.PerHead}/head", email));

            if (l.Settled > _lobbySettled)
            {
                var who = l.Members.FirstOrDefault(m => m.Paid && !_lobbyPaid.Contains(m.Email));
                _n.Emit(NotifyEvent.ArkilaPaid, P($"{l.Settled}/{l.Members.Count} settled", who != null ? $"{who.Name} has paid ✔" : "", "paid" + l.Settled));
            }
            if (l.Ready && !_lobbyReady)
                _n.Emit(NotifyEvent.ArkilaReady, P("Ready for Dispatch", "Everyone has paid. Handa na ang biyahe!", l.RentalId.ToString()));
        }
        _lobbyMembers = members;
        _lobbyPaid = paid;
        _lobbySettled = l.Settled;
        _lobbyReady = l.Ready;
    }

    private bool SameUser(string email) => string.Equals(email, _user.Email, StringComparison.OrdinalIgnoreCase);

    // ======================= MAP EFFECTS (separate layer, never touches the vehicle/TODA pins) =======================
    private static string Enc(string s) => WebUtility.HtmlEncode(s);

    private static string ColorFor(string dest)
    {
        string[] palette = { "#2563EB", "#10B981", "#8B5CF6", "#EC4899", "#F97316" };
        int h = 0;
        foreach (char c in dest ?? "") h = (h * 31 + c) & 0x7fffffff;
        return palette[h % palette.Length];
    }

    private sealed record Cluster(string Seed, double Lat, double Lng, int Count, string Dest);

    private static List<Cluster> Clusters(List<WaitingDto> list)
    {
        var res = new List<Cluster>();
        var used = new HashSet<string>();
        foreach (var w in list)
        {
            if (used.Contains(w.Email)) continue;
            var grp = list.Where(o => !used.Contains(o.Email) && Geo.Meters(w.Lat, w.Lng, o.Lat, o.Lng) <= 30).ToList();
            if (grp.Count < 3) continue;
            foreach (var g in grp) used.Add(g.Email);
            res.Add(new Cluster(w.Email, grp.Average(g => g.Lat), grp.Average(g => g.Lng), grp.Count, w.Dest));
        }
        return res;
    }

    private async Task PushFxAsync(NotifyState? n)
    {
        var items = new List<object>();
        if (n != null && _driver)
        {
            var clusters = Clusters(n.Waiting);
            var clustered = new HashSet<string>();
            foreach (var c in clusters)
            {
                foreach (var w in n.Waiting.Where(w => Geo.Meters(c.Lat, c.Lng, w.Lat, w.Lng) <= 45)) clustered.Add(w.Email);
                items.Add(new { key = "h:" + c.Seed, lat = c.Lat, lng = c.Lng, z = 700,
                    html = $"<div class='fx-hot'><b>{c.Count}</b> waiting → {Enc(c.Dest)}</div>" });
            }
            foreach (var w in n.Waiting.Where(w => !clustered.Contains(w.Email)))
            {
                string html = w.Waving
                    ? "<div class='fx-wave'><i></i><b>👋</b></div>"
                    : $"<div class='fx-dot' style='--c:{ColorFor(w.Dest)}'></div>";
                items.Add(new { key = "w:" + w.Email, lat = w.Lat, lng = w.Lng, z = w.Waving ? 750 : 400, html });
            }
            foreach (var p in n.Paras)
                items.Add(new { key = "p:" + p.Id, lat = p.DropLat, lng = p.DropLng, z = 800,
                    html = $"<div class='fx-flag'><b>🚩</b><span>Para • {Math.Max(0, (int)p.DistM)} m</span></div>" });
        }
        else if (n != null)
        {
            foreach (var fw in n.FriendsWaiting)
                items.Add(new { key = "fw:" + fw.Email, lat = fw.Lat, lng = fw.Lng, z = 450,
                    html = $"<div class='fx-friend'>👫<span>{Enc(fw.Name)}</span></div>" });
            if (n.MyPara is { Status: "SENT" } mp)
                items.Add(new { key = "mp", lat = mp.DropLat, lng = mp.DropLng, z = 800,
                    html = $"<div class='fx-flag'><b>🚩</b><span>Drop-off • {Math.Max(0, (int)mp.DistM)} m</span></div>" });
        }

        string json = JsonSerializer.Serialize(items);
        if (json == _lastFx) return;
        _lastFx = json;
        await _mapJs($"fxSet({json})");
    }

    private void HabitualTrafficPass(NotifyState? n, bool first)
    {
        if (n?.HabitualAlerts == null || n.HabitualAlerts.Count == 0) return;
        foreach (var a in n.HabitualAlerts)
        {
            string key = $"{a.AreaName}:{a.Status}";
            if (_seenHabitual.Add(key))
            {
                _n.Emit(NotifyEvent.HabitualTrafficAlert, new NotifyPayload
                {
                    Title = $"{a.AreaName} • {a.Status} traffic",
                    Body = $"{a.RideCount} rides logged • {a.EstLabel}",
                    Key = a.AreaName,
                    Accent = a.Status == "HEAVY" ? "#DC2626" : "#F59E0B"
                });
            }
        }
        // Keep clean if traffic clears
        var active = n.HabitualAlerts.Select(a => $"{a.AreaName}:{a.Status}").ToHashSet();
        _seenHabitual.RemoveWhere(k => !active.Contains(k));
    }
}
