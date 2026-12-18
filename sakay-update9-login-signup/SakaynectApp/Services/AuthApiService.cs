using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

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
    [property: JsonPropertyName("riding")] bool IsRiding,
    bool AvailableForRent,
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

public record RentalDto(
    long Id,
    string CommuterEmail,
    string CommuterName,
    string VehicleType,
    int PassengerCount,
    string PickupLocation,
    double PickupLat,
    double PickupLng,
    string DropoffLocation,
    double DropoffLat,
    double DropoffLng,
    int FareAmount,
    string Status,
    string? DriverEmail,
    string? DriverPlate,
    int? Rating
);

public record FriendLocationDto(
    string FriendName,
    string FriendEmail,
    string Role,
    string? Plate,
    long? VehicleId,
    string? VehicleType,
    string? Label,
    double? Lat,
    double? Lng,
    bool Riding,
    string StatusText
);

public record TripInfoDto(
    string Mode,
    bool Riding,
    string RouteName,
    string VehicleType,
    int Passengers,
    int Capacity,
    int Boarded,
    double KmToGo,
    double RouteKm,
    int FarePerPax,
    int EstimatedEarnings
);

public record BoardEventDto(int Seq, string StopName, int Count, int Earned);

public record TransitStateResponse(
    List<VehicleDto> Vehicles,
    List<TodaDto> Todas,
    List<RouteStopDto> Stops,
    List<FriendLocationDto> FriendLocations,
    RentalDto? ActiveRental,
    RentalDto? PendingRentRequest,
    TripInfoDto? TripInfo,
    BoardEventDto? BoardEvent,
    double[][]? ActiveRoutePath,
    string? MyBoardedPlate
);

public class AuthApiService
{
    private readonly HttpClient _httpClient;
    public HttpClient Http => _httpClient;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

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
        string fullName, string email, string password, string role,
        string? vehicleType, string? vehiclePlate, string? todaName, string? lockedRoute)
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

    public async Task<TransitStateResponse?> GetLiveStateAsync(string email, string? vehicleType = null)
    {
        try
        {
            string url = $"/api/transit/state?email={Uri.EscapeDataString(email)}&vehicleType={Uri.EscapeDataString(vehicleType ?? "")}";
            return await _httpClient.GetFromJsonAsync<TransitStateResponse>(url, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    public async Task<Dictionary<string, double[][]>?> GetRoutesAsync()
    {
        try
        {
            return await _httpClient.GetFromJsonAsync<Dictionary<string, double[][]>>("/api/transit/routes", JsonOptions);
        }
        catch { return null; }
    }

    public async Task<bool> BoardVehicleAsync(string email, string plate)
    {
        try
        {
            var res = await _httpClient.PostAsJsonAsync("/api/transit/ride/board", new { email, plate });
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> LeaveVehicleAsync(string email)
    {
        try
        {
            var res = await _httpClient.PostAsJsonAsync("/api/transit/ride/leave", new { email });
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> UpdateDriverOccupancyAsync(string plate, int passengers)
    {
        try
        {
            var res = await _httpClient.PostAsJsonAsync("/api/transit/driver/occupancy", new { plate, passengers });
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> ToggleDriverRideAsync(string plate, bool isRiding)
    {
        try
        {
            var res = await _httpClient.PostAsJsonAsync("/api/transit/driver/ride", new { plate, isRiding });
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<RentalDto?> RequestRentalAsync(
        string commuterEmail, string commuterName, string vehicleType, int passengerCount,
        string pickupLocation, double pickupLat, double pickupLng,
        string dropoffLocation, double dropoffLat, double dropoffLng)
    {
        try
        {
            var res = await _httpClient.PostAsJsonAsync("/api/transit/rent/request", new
            {
                commuterEmail, commuterName, vehicleType, passengerCount,
                pickupLocation, pickupLat, pickupLng,
                dropoffLocation, dropoffLat, dropoffLng
            });
            return res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<RentalDto>(JsonOptions) : null;
        }
        catch { return null; }
    }

    public async Task<bool> RespondRentalAsync(long rentalId, bool accept, string driverEmail, string driverPlate)
    {
        try
        {
            var res = await _httpClient.PostAsJsonAsync("/api/transit/rent/respond", new { rentalId, accept, driverEmail, driverPlate });
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> StartRentalTripAsync(long rentalId)
    {
        try
        {
            var res = await _httpClient.PostAsJsonAsync("/api/transit/rent/start", new { rentalId });
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> CompleteRentalTripAsync(long rentalId)
    {
        try
        {
            var res = await _httpClient.PostAsJsonAsync("/api/transit/rent/complete", new { rentalId });
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> RateRentalAsync(long rentalId, int rating)
    {
        try
        {
            var res = await _httpClient.PostAsJsonAsync("/api/transit/rent/rate", new { rentalId, rating });
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<bool> AddFriendAsync(string userEmail, string friendName, string role)
    {
        try
        {
            var res = await _httpClient.PostAsJsonAsync("/api/transit/friends/add", new
            {
                userEmail, friendName, friendEmail = "", role
            });
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }
}
