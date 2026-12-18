using System.Net.Http.Json;
using System.Text.Json;

namespace SakaynectApp.Notify;

/// <summary>Talks to the optional /api/notify endpoints. Every call is failure-safe.</summary>
public sealed class NotifyApi
{
    private readonly HttpClient _http;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public NotifyApi(HttpClient http) => _http = http;

    public async Task<NotifyState?> GetStateAsync(string email, string role, string plate, string route, string vehicleType)
    {
        try
        {
            string url = $"/api/notify/state?email={Uri.EscapeDataString(email)}&role={role}&plate={Uri.EscapeDataString(plate)}" +
                         $"&route={Uri.EscapeDataString(route)}&vehicleType={Uri.EscapeDataString(vehicleType)}";
            return await _http.GetFromJsonAsync<NotifyState>(url, Json);
        }
        catch { return null; }
    }

    public async Task<ReviewSummaryDto?> GetReviewsAsync(string plate)
    {
        try { return await _http.GetFromJsonAsync<ReviewSummaryDto>($"/api/notify/reviews?plate={Uri.EscapeDataString(plate)}", Json); }
        catch { return null; }
    }

    public async Task<bool> PostAsync(string path, object body)
    {
        try
        {
            var res = await _http.PostAsJsonAsync(path, body, Json);
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }
}
