namespace SakaynectApp.Services;

public record Sharing(bool Friends, bool Drivers);

public record Profile(long Id, string FullName, string Email, string Role, string? VehicleType, string? VehiclePlate,
    string? Terminal, string? Route, bool DriverVerified, bool DriverDeclined, bool Admin, Sharing Sharing)
{
    public bool IsDriver => Role == "DRIVER";
}

public record SignedIn(string Token, Profile User);
public record Terminal(long Id, string Name, string VehicleType, string RouteName, string AreaName, double Lat, double Lng);
public record RouteStop(long Id, string Name, string RouteName, double Lat, double Lng);
public record TransitRoute(string Name, double[][] Path, List<RouteStop> Stops);
public record Corridor(string Name, string Level, string Source, int? Kph, int Vehicles, bool Usual, double[][] Path);
public record Friend(long Id, string Name, string Email, string Role, bool Sharing);
public record FriendList(List<Friend> Friends, List<Friend> Incoming, List<Friend> Outgoing);
public record DriverAccount(long Id, string FullName, string Email, string? VehicleType, string? VehiclePlate, string? Terminal,
    string? Route, string Status, DateTimeOffset Joined);
public record Eta(bool Available, string? Reason, int? MinMinutes, int? MaxMinutes, int? Meters, string? Basis);

// live frames from /ws/live
public record LiveVehicle(string Plate, string Type, string Route, string Label, int Capacity, string Status,
    double Lat, double Lng, double? Heading, int Kph, bool OnRoute, long At);
public record LiveFriend(long Id, string Name, double Lat, double Lng, string Activity, string? Plate, string? VehicleType, long At);
public record LiveCommuter(string Id, double Lat, double Lng, int Meters, string Activity, string? Route, long At);
public record LiveSelf(bool Online, string? Aboard, bool ShareFriends, bool ShareDrivers);
public record LiveFrame(long Now, List<LiveVehicle>? Vehicles, List<string>? Gone, List<LiveFriend>? Friends,
    List<LiveCommuter>? Commuters, LiveSelf? Me);
