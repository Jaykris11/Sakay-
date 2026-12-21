namespace SakaynectApp.Notify;

/// <summary>
/// EVENT -> NOTIFICATION MATRIX.
/// One place that says, for every event: who sees it, how loud it is, what it looks like,
/// which sound plays, which vibration plays, and how often it may repeat.
/// To change the feel of the app, edit this table only.
/// </summary>
public static class NotifyMatrix
{
    private const string Blue = "#2563EB", Green = "#047857", Amber = "#F59E0B", Red = "#DC2626",
                         Purple = "#7C3AED", Navy = "#0F2954", Teal = "#0D9488";

    private static NotifySpec S(NotifyEvent e, NotifyRole r, NotifyPriority p, string icon, string accent,
        NotifySound snd, NotifyHaptic hap, int cd = 0, bool banner = true, bool voice = false, string? group = null, bool sticky = false)
        => new(e, r, p, icon, accent, snd, hap, cd, banner, voice, group, sticky);

    private const NotifyRole C = NotifyRole.Commuter, D = NotifyRole.Driver, B = NotifyRole.Both;
    private const NotifyPriority Am = NotifyPriority.Ambient, St = NotifyPriority.Standard, Ur = NotifyPriority.Urgent;

    public static readonly IReadOnlyDictionary<NotifyEvent, NotifySpec> All = new Dictionary<NotifyEvent, NotifySpec>
    {
        // ---------------- COMMUTER ----------------
        [NotifyEvent.BroadcastLocation]  = S(NotifyEvent.BroadcastLocation, C, Am, "📡", Blue,   NotifySound.Sonar,  NotifyHaptic.None,   cd: 60_000),
        [NotifyEvent.WaveSent]           = S(NotifyEvent.WaveSent,          C, St, "👋", Amber,  NotifySound.Pop,    NotifyHaptic.Pulse,  cd: 5_000),
        [NotifyEvent.Boarded]            = S(NotifyEvent.Boarded,           C, St, "🚌", Green,  NotifySound.Chime,  NotifyHaptic.Tap,    cd: 3_000),
        [NotifyEvent.SeatsLow]           = S(NotifyEvent.SeatsLow,          C, Am, "💺", Amber,  NotifySound.Tick,   NotifyHaptic.None,   cd: 30_000),
        [NotifyEvent.ParaSent]           = S(NotifyEvent.ParaSent,          C, Ur, "🔔", Red,    NotifySound.Bell,   NotifyHaptic.Heavy,  cd: 2_000),
        [NotifyEvent.ParaDropped]        = S(NotifyEvent.ParaDropped,       C, St, "🙏", Green,  NotifySound.Fanfare,NotifyHaptic.Double, cd: 3_000),
        [NotifyEvent.FriendRiding]       = S(NotifyEvent.FriendRiding,      C, St, "👫", Purple, NotifySound.Chime,  NotifyHaptic.Tap,    cd: 20_000),
        [NotifyEvent.FriendSameVehicle]  = S(NotifyEvent.FriendSameVehicle, C, St, "🎉", Purple, NotifySound.Fanfare,NotifyHaptic.Double, cd: 20_000),
        [NotifyEvent.FriendWaiting]      = S(NotifyEvent.FriendWaiting,     C, Am, "📍", Purple, NotifySound.Ping,   NotifyHaptic.None,   cd: 60_000),
        [NotifyEvent.SeatHeldForMe]      = S(NotifyEvent.SeatHeldForMe,     C, St, "💺", Teal,   NotifySound.Chime,  NotifyHaptic.Double, cd: 5_000, sticky: true),
        [NotifyEvent.SeatHoldPlaced]     = S(NotifyEvent.SeatHoldPlaced,    C, St, "💺", Teal,   NotifySound.Pop,    NotifyHaptic.Tap,    cd: 2_000, sticky: true),
        [NotifyEvent.SeatHoldExpired]    = S(NotifyEvent.SeatHoldExpired,   C, Am, "⌛", Red,    NotifySound.Tick,   NotifyHaptic.None,   cd: 5_000),
        [NotifyEvent.ArkilaInvite]       = S(NotifyEvent.ArkilaInvite,      C, St, "👥", Blue,   NotifySound.Chime,  NotifyHaptic.Double, cd: 30_000),
        [NotifyEvent.RentAccepted]       = S(NotifyEvent.RentAccepted,      C, St, "✅", Green,  NotifySound.Chime,  NotifyHaptic.Double, cd: 3_000),
        [NotifyEvent.RentStarted]        = S(NotifyEvent.RentStarted,       C, St, "🚗", Blue,   NotifySound.Pop,    NotifyHaptic.Tap,    cd: 3_000),
        [NotifyEvent.RentArrived]        = S(NotifyEvent.RentArrived,       C, Ur, "🏁", Green,  NotifySound.Fanfare,NotifyHaptic.Heavy,  cd: 3_000),

        [NotifyEvent.RateRide]           = S(NotifyEvent.RateRide,          C, St, "⭐", Amber,  NotifySound.Chime,  NotifyHaptic.Tap,    cd: 15_000, banner: false),

        // ---------------- DRIVER (glanceable, bigger, louder for urgent) ----------------
        [NotifyEvent.CommuterNearby]     = S(NotifyEvent.CommuterNearby,    D, Am, "🙋", Blue,   NotifySound.Sonar,  NotifyHaptic.None,   cd: 25_000, group: "commuters"),
        [NotifyEvent.AbangHotspot]       = S(NotifyEvent.AbangHotspot,      D, St, "📍", Amber,  NotifySound.Sonar,  NotifyHaptic.Tap,    cd: 45_000),
        [NotifyEvent.WaveReceived]       = S(NotifyEvent.WaveReceived,      D, Ur, "👋", Amber,  NotifySound.Chime,  NotifyHaptic.Urgent, cd: 8_000),
        [NotifyEvent.PassengerBoarded]   = S(NotifyEvent.PassengerBoarded,  D, St, "💰", Green,  NotifySound.Coin,   NotifyHaptic.Tap,    cd: 1_200, banner: false),
        [NotifyEvent.FuelCovered]        = S(NotifyEvent.FuelCovered,       D, St, "⛽", Blue,   NotifySound.Chime,  NotifyHaptic.Double, cd: 10_000),
        [NotifyEvent.BoundaryCovered]    = S(NotifyEvent.BoundaryCovered,   D, Ur, "🏆", Green,  NotifySound.Fanfare,NotifyHaptic.Heavy,  cd: 10_000),
        [NotifyEvent.ParaReceived]       = S(NotifyEvent.ParaReceived,      D, Ur, "🔔", Red,    NotifySound.Bell,   NotifyHaptic.Urgent, cd: 4_000, voice: true),
        [NotifyEvent.PassengerDropped]   = S(NotifyEvent.PassengerDropped,  D, Am, "⬇️", Navy,   NotifySound.Tick,   NotifyHaptic.None,   cd: 6_000),
        [NotifyEvent.SeatHeld]           = S(NotifyEvent.SeatHeld,          D, Am, "💺", Teal,   NotifySound.Pop,    NotifyHaptic.None,   cd: 10_000),
        [NotifyEvent.KumpareReceived]    = S(NotifyEvent.KumpareReceived,   D, St, "📻", Purple, NotifySound.Chirp,  NotifyHaptic.Double, cd: 10_000),
        [NotifyEvent.KumpareSent]        = S(NotifyEvent.KumpareSent,       D, Am, "📻", Purple, NotifySound.Chirp,  NotifyHaptic.Tap,    cd: 3_000),
        [NotifyEvent.RideStarted]        = S(NotifyEvent.RideStarted,       D, St, "▶️", Green,  NotifySound.Chime,  NotifyHaptic.Double, cd: 3_000),
        [NotifyEvent.RideStopped]        = S(NotifyEvent.RideStopped,       D, Am, "⏹", Red,    NotifySound.Tick,   NotifyHaptic.Tap,    cd: 3_000),
        [NotifyEvent.RentRequest]        = S(NotifyEvent.RentRequest,       D, Ur, "🚗", Blue,   NotifySound.Bell,   NotifyHaptic.Urgent, cd: 8_000),

        [NotifyEvent.RatingReceived]     = S(NotifyEvent.RatingReceived,    D, St, "⭐", Amber,  NotifySound.Coin,   NotifyHaptic.Double, cd: 3_000),

        // ---------------- BOTH ----------------
        [NotifyEvent.ArkilaJoined]       = S(NotifyEvent.ArkilaJoined,      B, St, "➕", Blue,   NotifySound.Pop,    NotifyHaptic.Tap,    cd: 1_500),
        [NotifyEvent.ArkilaLeft]         = S(NotifyEvent.ArkilaLeft,        B, Am, "➖", Navy,   NotifySound.Tick,   NotifyHaptic.None,   cd: 1_500),
        [NotifyEvent.ArkilaPaid]         = S(NotifyEvent.ArkilaPaid,        B, St, "✔️", Green,  NotifySound.Ping,   NotifyHaptic.Tap,    cd: 1_000),
        [NotifyEvent.ArkilaReady]        = S(NotifyEvent.ArkilaReady,       B, Ur, "🚦", Green,  NotifySound.Fanfare,NotifyHaptic.Heavy,  cd: 10_000),
        [NotifyEvent.HabitualTrafficAlert] = S(NotifyEvent.HabitualTrafficAlert, B, St, "🚦", Amber, NotifySound.Ping, NotifyHaptic.Tap, cd: 120_000),
        [NotifyEvent.Info]               = S(NotifyEvent.Info,              B, Am, "ℹ️", Blue,   NotifySound.Tick,   NotifyHaptic.None,   cd: 800),
        [NotifyEvent.Error]              = S(NotifyEvent.Error,             B, St, "⚠️", Red,    NotifySound.Alert,  NotifyHaptic.Double, cd: 1_500),
    };

    public static NotifySpec Get(NotifyEvent e) => All[e];

    public static int DurationFor(NotifyPriority p) => p switch
    {
        NotifyPriority.Urgent => 7000,
        NotifyPriority.Standard => 4200,
        _ => 2600
    };
}
