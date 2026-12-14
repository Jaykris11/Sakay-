using System.Net.Http.Json;
using System.Text.Json;

namespace SakaynectApp.Services;

public record LoginRequest(string Email, string Password, string Role);

public record RegisterRequest(
    string FullName,
    string Email,
    string Password,
    string Role,
    string? VehicleType,
    string? VehiclePlate,
    string? TodaName,
    string? LockedRoute
);

public record AuthResponse(
    bool Success,
    string Message,
    long? UserId,
    string? FullName,
    string? Email,
    string? Role,
    string? VehicleType,
    string? VehiclePlate,
    string? TodaName,
    string? LockedRoute
);

public record VehicleDto(
    long Id,
    string Label,
    string Plate,
    string VehicleType,
    string TodaName,
    string RouteName,
    string? DriverEmail,
    int Passengers,
    int Capacity,
    double Lat,
    double Lng,
    int WaypointIndex,
    string DirectionText
);

public record TodaDto(
    long Id,
    string Name,
    string VehicleType,
    string RouteName,
    string AreaName,
    double Lat,
    double Lng,
    int Capacity,
    int ParkedInside,
    int EtdSeconds,
    int QueueLeft
);

public record RouteStopDto(
    long Id,
    string Name,
    string RouteName,
    double Lat,
    double Lng,
    int WaitingCount
);

public record FriendshipDto(
    long Id,
    string UserEmail,
    string FriendEmail,
    string FriendName,
    string Role,
    string? RidingVehiclePlate
);

public record TransitStateResponse(
    List<VehicleDto> Vehicles,
    List<TodaDto> Todas,
    List<RouteStopDto> Stops,
    List<FriendshipDto> Friends,
    Dictionary<string, double[][]> RouteWaypoints
);

public class AuthApiService
{
    private readonly HttpClient _httpClient;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    // Android Emulator reaches PC localhost via 10.0.2.2.
    // For a physical Android phone on the same Wi-Fi, replace 10.0.2.2 with your PC's local IP.
    public static string BaseUrl =>
        DeviceInfo.Platform == DevicePlatform.Android
            ? "http://10.0.2.2:8080"
            : "http://localhost:8080";

    public AuthApiService()
    {
        _httpClient = new HttpClient
        {
            BaseAddress = new Uri(BaseUrl),
            Timeout = TimeSpan.FromSeconds(15)
        };
    }

    public async Task<AuthResponse> LoginAsync(string email, string password, string role)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password, role));
            var result = await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
            return result ?? new AuthResponse(false, "Empty response from server.", null, null, null, null, null, null, null, null);
        }
        catch (Exception ex)
        {
            return new AuthResponse(false, $"Cannot connect to Sakay! server ({BaseUrl}): {ex.Message}", null, null, null, null, null, null, null, null);
        }
    }

    public async Task<AuthResponse> RegisterAsync(
        string fullName,
        string email,
        string password,
        string role,
        string? vehicleType,
        string? vehiclePlate,
        string? todaName,
        string? lockedRoute)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(
                "/api/auth/register",
                new RegisterRequest(fullName, email, password, role, vehicleType, vehiclePlate, todaName, lockedRoute));
            var result = await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
            return result ?? new AuthResponse(false, "Empty response from server.", null, null, null, null, null, null, null, null);
        }
        catch (Exception ex)
        {
            return new AuthResponse(false, $"Cannot connect to Sakay! server ({BaseUrl}): {ex.Message}", null, null, null, null, null, null, null, null);
        }
    }

    public async Task<TransitStateResponse?> GetLiveStateAsync(string email)
    {
        try
        {
            return await _httpClient.GetFromJsonAsync<TransitStateResponse>(
                $"/api/transit/state?email={Uri.EscapeDataString(email)}",
                JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    public async Task<bool> UpdateDriverOccupancyAsync(string plate, int passengers)
    {
        try
        {
            var res = await _httpClient.PostAsJsonAsync("/api/transit/driver/occupancy", new { plate, passengers });
            return res.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> AddFriendAsync(string userEmail, string friendName, string role)
    {
        try
        {
            var res = await _httpClient.PostAsJsonAsync("/api/transit/friends/add", new
            {
                userEmail,
                friendName,
                friendEmail = "",
                role
            });
            return res.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}
