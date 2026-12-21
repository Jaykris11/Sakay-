namespace SakaynectApp.Notify;

// Mirrors /api/notify/state (see NotifyController.java). Plain classes so missing fields never break parsing.
public class WaitingDto { public string Email { get; set; } = ""; public string Name { get; set; } = ""; public double Lat { get; set; } public double Lng { get; set; } public string Dest { get; set; } = ""; public string Tag { get; set; } = ""; public bool Waving { get; set; } }
public class WaveDto { public string Email { get; set; } = ""; public string Name { get; set; } = ""; public double Lat { get; set; } public double Lng { get; set; } public string Tag { get; set; } = ""; public long Ts { get; set; } public double DistM { get; set; } public string Plate { get; set; } = ""; }
public class ParaDto { public long Id { get; set; } public string Email { get; set; } = ""; public string Name { get; set; } = ""; public string Plate { get; set; } = ""; public double DropLat { get; set; } public double DropLng { get; set; } public double DistM { get; set; } public string Status { get; set; } = ""; public long CreatedMs { get; set; } }
public class HoldDto { public long Id { get; set; } public string Plate { get; set; } = ""; public string ByName { get; set; } = ""; public string ForName { get; set; } = ""; public string ByEmail { get; set; } = ""; public string ForEmail { get; set; } = ""; public long ExpiresMs { get; set; } }
public class PingDto { public long Id { get; set; } public string FromName { get; set; } = ""; public string Plate { get; set; } = ""; public string Preset { get; set; } = ""; public double Lat { get; set; } public double Lng { get; set; } public long Ts { get; set; } }
public class FriendWaitingDto { public string Name { get; set; } = ""; public string Email { get; set; } = ""; public double Lat { get; set; } public double Lng { get; set; } }
public class MemberDto { public string Email { get; set; } = ""; public string Name { get; set; } = ""; public bool Paid { get; set; } public bool Host { get; set; } }
public class LobbyDto { public long RentalId { get; set; } public string HostName { get; set; } = ""; public string Pickup { get; set; } = ""; public string Dropoff { get; set; } = ""; public int TotalFare { get; set; } public int PerHead { get; set; } public List<MemberDto> Members { get; set; } = new(); public int Settled { get; set; } public bool Ready { get; set; } public string RentalStatus { get; set; } = ""; }
public class InviteDto { public long RentalId { get; set; } public string HostName { get; set; } = ""; public string Pickup { get; set; } = ""; public string Dropoff { get; set; } = ""; public int PerHead { get; set; } public int Members { get; set; } }
public class ShiftDto { public int Earned { get; set; } public int FuelTarget { get; set; } public int BoundaryTarget { get; set; } public string Stage { get; set; } = "FUEL"; }

public class RatingBriefDto { public double Avg { get; set; } public int Count { get; set; } }
public class TrafficSegmentDto
{
    public string AreaName { get; set; } = "";
    public string RouteName { get; set; } = "";
    public string Status { get; set; } = "LIGHT";
    public string Color { get; set; } = "#10B981";
    public int EstClearMinutes { get; set; }
    public string EstLabel { get; set; } = "";
    public string Reason { get; set; } = "";
    public double[][] Pts { get; set; } = Array.Empty<double[]>();
}
public class HabitualAlertDto
{
    public string AreaName { get; set; } = "";
    public int RideCount { get; set; }
    public string Status { get; set; } = "MODERATE";
    public int EstClearMinutes { get; set; }
    public string EstLabel { get; set; } = "";
}
public class ReviewDto { public long Id { get; set; } public string Name { get; set; } = ""; public int Stars { get; set; } public List<string> Tags { get; set; } = new(); public string Comment { get; set; } = ""; public long CreatedMs { get; set; } public string Source { get; set; } = ""; }
public class ReviewBrief { public double Avg { get; set; } public int Count { get; set; } public long LatestId { get; set; } public int LatestStars { get; set; } public string LatestName { get; set; } = ""; public string LatestComment { get; set; } = ""; }
public class ReviewSummaryDto { public string Plate { get; set; } = ""; public double Avg { get; set; } public int Count { get; set; } public int[] Dist { get; set; } = Array.Empty<int>(); public List<ReviewDto> Reviews { get; set; } = new(); }

public class NotifyState
{
    public long NowMs { get; set; }
    public List<WaitingDto> Waiting { get; set; } = new();
    public List<WaveDto> Waves { get; set; } = new();
    public List<ParaDto> Paras { get; set; } = new();
    public ParaDto? MyPara { get; set; }
    public List<HoldDto> Holds { get; set; } = new();
    public List<PingDto> Kumpare { get; set; } = new();
    public List<FriendWaitingDto> FriendsWaiting { get; set; } = new();
    public LobbyDto? Lobby { get; set; }
    public List<InviteDto> Invites { get; set; } = new();
    public ShiftDto? Shift { get; set; }
    public ReviewBrief? Reviews { get; set; }
    public Dictionary<string, RatingBriefDto> Ratings { get; set; } = new();
    public List<TrafficSegmentDto> Traffic { get; set; } = new();
    public List<HabitualAlertDto> HabitualAlerts { get; set; } = new();
}

public static class Geo
{
    public static double Meters(double lat1, double lng1, double lat2, double lng2)
    {
        const double R = 6371000.0;
        double dLat = (lat2 - lat1) * Math.PI / 180, dLng = (lng2 - lng1) * Math.PI / 180;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(lat1 * Math.PI / 180) * Math.Cos(lat2 * Math.PI / 180) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return 2 * R * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}
