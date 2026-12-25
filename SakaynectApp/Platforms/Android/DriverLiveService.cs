using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.App;

namespace SakaynectApp;

/// <summary>
/// Runs only while a driver is live. Its notification tells the driver they are visible, and it lets Android
/// keep delivering GPS to the app when the screen is off.
/// </summary>
[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeLocation)]
public class DriverLiveService : Service
{
    private const string Channel = "driver_live";

    public static void Set(bool live)
    {
        var context = Platform.AppContext;
        var intent = new Intent(context, typeof(DriverLiveService));
        if (!live) context.StopService(intent);
        else if (OperatingSystem.IsAndroidVersionAtLeast(26)) context.StartForegroundService(intent);
        else context.StartService(intent);
    }

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(26))
            ((NotificationManager)GetSystemService(NotificationService)!).CreateNotificationChannel(
                new NotificationChannel(Channel, "Driver live status", NotificationImportance.Low));
        var open = PendingIntent.GetActivity(this, 0, new Intent(this, typeof(MainActivity)), PendingIntentFlags.Immutable);
        var notification = new NotificationCompat.Builder(this, Channel)
            .SetContentTitle("You're live on Komyut")!
            .SetContentText("Commuters can see your vehicle. Open Komyut to go offline.")!
            .SetSmallIcon(Resource.Drawable.ic_map)!
            .SetContentIntent(open)!
            .SetOngoing(true)!
            .Build()!;
        if (OperatingSystem.IsAndroidVersionAtLeast(29)) StartForeground(1, notification, ForegroundService.TypeLocation);
        else StartForeground(1, notification);
        return StartCommandResult.NotSticky;   // never restart by itself: being live is the driver's choice
    }

    /// <summary>Swiping the app away ends the session, so the notification must not linger.</summary>
    public override void OnTaskRemoved(Intent? rootIntent)
    {
        StopSelf();
        base.OnTaskRemoved(rootIntent);
    }
}
