using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;

namespace SakaynectApp.Services;

/// <summary>A failure whose message can be shown to the user as is.</summary>
public class ApiException(string message, HttpStatusCode? status = null) : Exception(message)
{
    public HttpStatusCode? Status { get; } = status;
}

/// <summary>REST calls and the signed-in session.</summary>
public class ApiClient
{
    private const string TokenKey = "komyut_token", ProfileKey = "komyut_profile";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;

    public string? Token { get; private set; }
    public Profile? User { get; private set; }

    /// <summary>The server no longer accepts this session.</summary>
    public event Action? SessionExpired;

    public static string BaseUrl { get; } = ResolveBaseUrl();

    private static string ResolveBaseUrl()
    {
        var url = typeof(ApiClient).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "ApiUrl").Value!;
        // the Android emulator reaches the development computer at this address
        return DeviceInfo.Platform == DevicePlatform.Android ? url.Replace("//localhost", "//10.0.2.2") : url;
    }

    public ApiClient() => _http = new HttpClient { BaseAddress = new Uri(BaseUrl), Timeout = TimeSpan.FromSeconds(15) };

    /// <summary>Restores the last session from the device only, so opening the app never waits for the network.</summary>
    public async Task<bool> RestoreAsync()
    {
        try
        {
            var token = await SecureStorage.GetAsync(TokenKey);
            var profile = Preferences.Get(ProfileKey, "");
            if (string.IsNullOrEmpty(token) || profile == "") return false;
            User = JsonSerializer.Deserialize<Profile>(profile, Json);
            SetToken(token);
            return User != null;
        }
        catch
        {
            return false;   // unreadable storage means signing in again
        }
    }

    private void SetToken(string? token)
    {
        Token = token;
        _http.DefaultRequestHeaders.Authorization = token == null ? null : new AuthenticationHeaderValue("Bearer", token);
    }

    private void SetUser(Profile user)
    {
        User = user;
        Preferences.Set(ProfileKey, JsonSerializer.Serialize(user, Json));
    }

    private async Task<T?> SendAsync<T>(HttpMethod method, string path, object? body = null)
    {
        HttpResponseMessage res;
        try
        {
            using var req = new HttpRequestMessage(method, path) { Content = body == null ? null : JsonContent.Create(body, body.GetType(), options: Json) };
            res = await _http.SendAsync(req);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new ApiException("Can't reach Komyut. Check your internet connection and try again.");
        }
        using (res)
        {
            try
            {
                if (res.IsSuccessStatusCode)
                    return res.StatusCode == HttpStatusCode.NoContent ? default : await res.Content.ReadFromJsonAsync<T>(Json);
                string? message = null;
                try { message = (await res.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("message").GetString(); }
                catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { }
                if (res.StatusCode == HttpStatusCode.Unauthorized && Token != null) SessionExpired?.Invoke();
                throw new ApiException(string.IsNullOrEmpty(message) ? "Komyut is having trouble right now. Try again in a minute." : message, res.StatusCode);
            }
            catch (JsonException)
            {
                throw new ApiException("Komyut sent an answer this version can't read. Check for an app update.");
            }
        }
    }

    private async Task SignInAsync(string path, object body)
    {
        var res = (await SendAsync<SignedIn>(HttpMethod.Post, path, body))!;
        SetToken(res.Token);
        SetUser(res.User);
        await SecureStorage.SetAsync(TokenKey, res.Token);
    }

    public Task LoginAsync(string email, string password, string role) =>
        SignInAsync("/api/auth/login", new { email, password, role });

    public Task RegisterAsync(string fullName, string email, string password, string role, string? vehiclePlate, string? terminal) =>
        SignInAsync("/api/auth/register", new { fullName, email, password, role, vehiclePlate, terminal });

    public async Task LogoutAsync()
    {
        try { if (Token != null) await SendAsync<object>(HttpMethod.Post, "/api/auth/logout"); }
        catch (ApiException) { /* offline: the device still forgets the session */ }
        Forget();
    }

    public void Forget()
    {
        SetToken(null);
        User = null;
        SecureStorage.Remove(TokenKey);
        Preferences.Remove(ProfileKey);
    }

    public async Task RefreshProfileAsync() => SetUser((await SendAsync<Profile>(HttpMethod.Get, "/api/me"))!);

    public async Task SetSharingAsync(bool friends, bool drivers)
    {
        var saved = (await SendAsync<Sharing>(HttpMethod.Put, "/api/me/sharing", new Sharing(friends, drivers)))!;
        if (User != null) SetUser(User with { Sharing = saved });
    }

    public async Task<List<Terminal>> TerminalsAsync() => await SendAsync<List<Terminal>>(HttpMethod.Get, "/api/terminals") ?? [];
    public async Task<List<TransitRoute>> RoutesAsync() => await SendAsync<List<TransitRoute>>(HttpMethod.Get, "/api/routes") ?? [];
    public async Task<List<Corridor>> TrafficAsync() => await SendAsync<List<Corridor>>(HttpMethod.Get, "/api/traffic") ?? [];
    public async Task<FriendList> FriendsAsync() => (await SendAsync<FriendList>(HttpMethod.Get, "/api/friends"))!;
    public async Task<FriendList> AddFriendAsync(string email) => (await SendAsync<FriendList>(HttpMethod.Post, "/api/friends", new { email }))!;
    public async Task<FriendList> RemoveFriendAsync(long id) => (await SendAsync<FriendList>(HttpMethod.Delete, $"/api/friends/{id}"))!;

    public async Task<List<DriverAccount>> DriversAsync() => await SendAsync<List<DriverAccount>>(HttpMethod.Get, "/api/admin/drivers") ?? [];
    public async Task<DriverAccount> DecideAsync(long id, bool approved) => (await SendAsync<DriverAccount>(HttpMethod.Put, $"/api/admin/drivers/{id}", new { approved }))!;

    public async Task<Eta> EtaAsync(string plate, double lat, double lng) =>
        (await SendAsync<Eta>(HttpMethod.Get, FormattableString.Invariant($"/api/vehicles/{Uri.EscapeDataString(plate)}/eta?lat={lat}&lng={lng}")))!;

    public Task BoardAsync(string plate, double lat, double lng) => SendAsync<object>(HttpMethod.Post, "/api/ride", new { plate, lat, lng });
    public Task LeaveAsync() => SendAsync<object>(HttpMethod.Delete, "/api/ride");
}
