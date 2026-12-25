namespace SakaynectApp.Services;

public enum LocationState { Off, Denied, Unavailable, On }

/// <summary>GPS for this device. It only reports real fixes; nothing is repeated or guessed.</summary>
public class LocationService
{
    public LocationState State { get; private set; } = LocationState.Off;
    public Location? Last { get; private set; }
    public event Action<Location>? Moved;
    public event Action? StateChanged;

    public async Task StartAsync(bool driving)
    {
        if (State == LocationState.On) return;
        try
        {
            var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
            if (status != PermissionStatus.Granted) status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            if (status != PermissionStatus.Granted) { Set(LocationState.Denied); return; }

            Geolocation.LocationChanged += OnChanged;
            Geolocation.ListeningFailed += OnFailed;
            // commuters need less precision and fewer fixes, which is most of the battery cost
            var request = driving
                ? new GeolocationListeningRequest(GeolocationAccuracy.Best, TimeSpan.FromSeconds(3))
                : new GeolocationListeningRequest(GeolocationAccuracy.High, TimeSpan.FromSeconds(8));
            var started = await Geolocation.StartListeningForegroundAsync(request);
            Set(started ? LocationState.On : LocationState.Unavailable);
            if (!started) Detach();
        }
        catch (Exception)   // each platform throws its own types for "no GPS" or "location switched off"
        {
            Detach();
            Set(LocationState.Unavailable);
        }
    }

    public void Stop()
    {
        if (State == LocationState.On) Geolocation.StopListeningForeground();
        Detach();
        Set(LocationState.Off);
    }

    private void Detach()
    {
        Geolocation.LocationChanged -= OnChanged;
        Geolocation.ListeningFailed -= OnFailed;
    }

    private void OnChanged(object? s, GeolocationLocationChangedEventArgs e)
    {
        if (e.Location.IsFromMockProvider) return;
        Last = e.Location;
        MainThread.BeginInvokeOnMainThread(() => Moved?.Invoke(e.Location));
    }

    private void OnFailed(object? s, GeolocationListeningFailedEventArgs e) => MainThread.BeginInvokeOnMainThread(() =>
    {
        Detach();
        Set(LocationState.Unavailable);
    });

    private void Set(LocationState s)
    {
        if (State == s) return;
        State = s;
        StateChanged?.Invoke();
    }
}
