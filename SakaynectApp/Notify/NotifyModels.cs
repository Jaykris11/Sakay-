namespace SakaynectApp.Notify;

public enum NotifyPriority { Ambient, Standard, Urgent }
public enum NotifyRole { Commuter, Driver, Both }
public enum NotifySound { None, Chime, Coin, Ping, Sonar, Bell, Pop, Fanfare, Chirp, Alert, Tick }
public enum NotifyHaptic { None, Tap, Double, Urgent, Heavy, Pulse }

public enum NotifyEvent
{
    // ----- Commuter -----
    BroadcastLocation, WaveSent, Boarded, SeatsLow, ParaSent, ParaDropped,
    FriendRiding, FriendSameVehicle, FriendWaiting,
    SeatHeldForMe, SeatHoldPlaced, SeatHoldExpired,
    ArkilaInvite, RentAccepted, RentStarted, RentArrived, RateRide,

    // ----- Driver -----
    CommuterNearby, AbangHotspot, WaveReceived, PassengerBoarded,
    FuelCovered, BoundaryCovered, ParaReceived, PassengerDropped, SeatHeld,
    KumpareReceived, KumpareSent, RideStarted, RideStopped, RentRequest, RatingReceived,

    // ----- Both -----
    ArkilaJoined, ArkilaLeft, ArkilaPaid, ArkilaReady, HabitualTrafficAlert, Info, Error
}

/// <summary>One row of the Event-to-Notification matrix.</summary>
public sealed record NotifySpec(
    NotifyEvent Event,
    NotifyRole Role,
    NotifyPriority Priority,
    string Icon,
    string Accent,
    NotifySound Sound,
    NotifyHaptic Haptic,
    int CooldownMs = 0,        // same event+key is ignored inside this window
    bool Banner = true,        // false = sound/haptic only (existing UI already shows the visual)
    bool Voice = false,        // optional Taglish text-to-speech
    string? Group = null,      // events in the same group are merged into one banner
    bool Sticky = false);      // stays until dismissed / replaced

/// <summary>What happened (the dynamic part).</summary>
public sealed class NotifyPayload
{
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string? Key { get; set; }                 // cooldown / update-in-place key
    public string? Accent { get; set; }              // optional color override (e.g. red for PUNO)
    public string? ActionLabel { get; set; }
    public Func<Task>? Action { get; set; }
    public string? VoiceText { get; set; }
    public string? MapFx { get; set; }               // JS run on the map, e.g. fxBurst(...)
    public Func<string?>? LiveBody { get; set; }     // re-evaluated every second (countdowns); null = dismiss
    public Func<int, string>? Plural { get; set; }   // used when several grouped events are merged
}

public sealed class BannerModel
{
    public string Key { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string Icon { get; set; } = "🔔";
    public string Accent { get; set; } = "#2563EB";
    public NotifyPriority Priority { get; set; }
    public NotifyRole Role { get; set; }
    public int DurationMs { get; set; } = 4200;
    public bool Sticky { get; set; }
    public string? ActionLabel { get; set; }
    public Func<Task>? Action { get; set; }
    public Func<string?>? LiveBody { get; set; }
}
