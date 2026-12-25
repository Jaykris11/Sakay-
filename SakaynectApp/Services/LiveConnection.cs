using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace SakaynectApp.Services;

/// <summary>Keeps one WebSocket open to /ws/live and reconnects by itself. Events are raised on the main thread.</summary>
public class LiveConnection
{
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(45);   // the server speaks at least every 20 s

    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly Func<string?> _token;
    private CancellationTokenSource? _stop;
    private CancellationTokenSource _wake = new();
    private ClientWebSocket? _ws;
    private string? _view;
    private bool _online;

    public bool Connected { get; private set; }
    public event Action? Changed;
    /// <summary>A new connection: everything received before it is obsolete.</summary>
    public event Action? Opened;
    /// <summary>The parsed frame, plus its raw JSON for the map.</summary>
    public event Action<LiveFrame, string>? Frame;
    public event Action? Unauthorized;

    public LiveConnection(Func<string?> token) => _token = token;

    public void Start()
    {
        if (_stop != null) return;
        _stop = new CancellationTokenSource();
        Connectivity.Current.ConnectivityChanged += OnNetwork;
        _ = Task.Run(() => RunAsync(_stop.Token));
    }

    public void Stop()
    {
        if (_stop == null) return;
        Connectivity.Current.ConnectivityChanged -= OnNetwork;
        _stop.Cancel();
        _stop = null;
    }

    private void OnNetwork(object? s, ConnectivityChangedEventArgs e)
    {
        if (e.NetworkAccess == NetworkAccess.Internet) _wake.Cancel();   // retry now instead of waiting out the backoff
    }

    private async Task RunAsync(CancellationToken stop)
    {
        int failures = 0;
        while (!stop.IsCancellationRequested)
        {
            using var ws = new ClientWebSocket();
            ws.Options.SetRequestHeader("Authorization", "Bearer " + _token());
            ws.Options.CollectHttpResponseDetails = true;
            try
            {
                using (var connect = CancellationTokenSource.CreateLinkedTokenSource(stop))
                {
                    connect.CancelAfter(TimeSpan.FromSeconds(12));
                    await ws.ConnectAsync(new Uri(ApiClient.BaseUrl.Replace("http", "ws") + "/ws/live"), connect.Token);
                }
                _ws = ws;
                failures = 0;
                SetConnected(true);
                if (_view != null) await SendRawAsync(_view);
                if (_online) await SendRawAsync("""{"t":"online","on":true}""");
                using var pings = CancellationTokenSource.CreateLinkedTokenSource(stop);
                var pinging = PingAsync(pings.Token);
                try { await ReceiveAsync(ws, stop); }
                finally { pings.Cancel(); await pinging; }
            }
            catch (Exception) when (!stop.IsCancellationRequested)
            {
                if (ws.HttpStatusCode == HttpStatusCode.Unauthorized)
                {
                    MainThread.BeginInvokeOnMainThread(() => Unauthorized?.Invoke());
                    return;
                }
            }
            catch (Exception) { /* stopping */ }
            _ws = null;
            SetConnected(false);
            if (stop.IsCancellationRequested) return;

            // 1, 2, 4 … 30 s, with jitter so a restarted server isn't hit by everyone at once
            var wait = TimeSpan.FromSeconds(Math.Min(30, Math.Pow(2, failures++)) * (0.6 + Random.Shared.NextDouble() * 0.8));
            if (_wake.IsCancellationRequested) _wake = new CancellationTokenSource();
            using var delay = CancellationTokenSource.CreateLinkedTokenSource(stop, _wake.Token);
            try { await Task.Delay(wait, delay.Token); } catch (OperationCanceledException) { }
        }
    }

    private void SetConnected(bool on)
    {
        if (Connected == on) return;
        Connected = on;
        MainThread.BeginInvokeOnMainThread(() => { if (on) Opened?.Invoke(); Changed?.Invoke(); });
    }

    private async Task ReceiveAsync(ClientWebSocket ws, CancellationToken stop)
    {
        var buffer = new byte[16 * 1024];
        using var message = new MemoryStream();
        while (true)
        {
            using var quiet = CancellationTokenSource.CreateLinkedTokenSource(stop);
            quiet.CancelAfter(Silence);
            var r = await ws.ReceiveAsync(buffer, quiet.Token);
            if (r.MessageType == WebSocketMessageType.Close) return;
            message.Write(buffer, 0, r.Count);
            if (!r.EndOfMessage) continue;
            var json = Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
            message.SetLength(0);
            var frame = JsonSerializer.Deserialize<LiveFrame>(json, ApiClient.Json);
            if (frame != null) MainThread.BeginInvokeOnMainThread(() => Frame?.Invoke(frame, json));
        }
    }

    private async Task PingAsync(CancellationToken stop)
    {
        try
        {
            while (true)
            {
                await Task.Delay(25_000, stop);
                await SendRawAsync("""{"t":"ping"}""");
            }
        }
        catch (OperationCanceledException) { }
    }

    private async Task SendRawAsync(string json)
    {
        await _sendLock.WaitAsync();
        try
        {
            if (_ws is { State: WebSocketState.Open } ws)
                await ws.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, CancellationToken.None);
        }
        catch (Exception e) when (e is WebSocketException or ObjectDisposedException or InvalidOperationException) { /* the receive loop reconnects */ }
        finally { _sendLock.Release(); }
    }

    public void SetView(double s, double w, double n, double e)
    {
        _view = JsonSerializer.Serialize(new { t = "view", s, w, n, e });
        _ = SendRawAsync(_view);
    }

    public void SetOnline(bool on)
    {
        _online = on;
        _ = SendRawAsync(JsonSerializer.Serialize(new { t = "online", on }));
    }

    public void SendLocation(Location l, string? route) =>
        _ = SendRawAsync(JsonSerializer.Serialize(new { t = "loc", lat = l.Latitude, lng = l.Longitude, acc = l.Accuracy, spd = l.Speed, hdg = l.Course, route }));
}
