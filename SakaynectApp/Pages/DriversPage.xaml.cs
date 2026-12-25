using SakaynectApp.Controls;
using SakaynectApp.Services;

namespace SakaynectApp.Pages;

public record DriverRow(long Id, string Art, string Name, string Vehicle, string Terminal, string Route, string Contact, string Status)
{
    public bool HasRoute => Route != "";
    public bool CanApprove => Status != "APPROVED";
    public bool CanDecline => Status != "DECLINED";
    public string NoText => Status == "APPROVED" ? "Remove approval" : "Decline";
}

/// <summary>Where administrators approve or decline drivers.</summary>
public partial class DriversPage : ContentPage
{
    private static readonly (string Status, string Label, string None)[] Views =
        [("WAITING", "Waiting", "No one is waiting for approval"), ("APPROVED", "Approved", "No approved drivers yet"), ("DECLINED", "Declined", "No declined drivers")];

    private List<DriverAccount> _drivers = [];
    private int _view;

    public DriversPage()
    {
        InitializeComponent();
        for (int i = 0; i < Views.Length; i++)
        {
            var n = i;
            var b = new Button { Style = (Style)Application.Current!.Resources["Secondary"], FontSize = 14, HeightRequest = 38, CornerRadius = 19, Padding = 0 };
            b.Clicked += (_, _) => { _view = n; Draw(); };
            Filter.Add(b, i);
        }
        Draw();
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        Loading.IsRunning = Loading.IsVisible = true;
        Empty.IsVisible = Retry.IsVisible = false;
        try
        {
            _drivers = await App.Api.DriversAsync();
            Loading.IsRunning = Loading.IsVisible = false;
            Draw();
        }
        catch (ApiException e)
        {
            Loading.IsRunning = Loading.IsVisible = false;
            (EmptyArt.Source, EmptyText.Text) = ("scene_offline.png", e.Message);
            Empty.IsVisible = Retry.IsVisible = true;
        }
    }

    private void Draw()
    {
        foreach (var (b, i) in Filter.Children.OfType<Button>().Select((b, i) => (b, i)))
        {
            var n = _drivers.Count(d => d.Status == Views[i].Status);
            b.Text = n > 0 ? $"{Views[i].Label} ({n})" : Views[i].Label;
            b.BackgroundColor = Color.FromArgb(i == _view ? "#0B2265" : "#F3F5FA");
            b.TextColor = i == _view ? Colors.White : Color.FromArgb("#0A0A0A");
        }
        var rows = _drivers.Where(d => d.Status == Views[_view].Status).Select(d => new DriverRow(d.Id, HomePage.ArtOf(d.VehicleType ?? ""), d.FullName,
            $"{HomePage.NameOf(d.VehicleType ?? "")} {d.VehiclePlate}", d.Terminal ?? "", d.Route ?? "", $"{d.Email}, joined {d.Joined.LocalDateTime:MMM d}", d.Status)).ToList();
        List.ItemsSource = rows;
        List.IsVisible = rows.Count > 0;
        if (Loading.IsVisible) return;
        Empty.IsVisible = rows.Count == 0;
        Retry.IsVisible = false;
        (EmptyArt.Source, EmptyText.Text) = ("scene_checking.png", Views[_view].None);
        if (rows.Count == 0) EmptyArt.Pop(.7, 520);
    }

    private async Task DecideAsync(DriverRow row, bool approved)
    {
        try
        {
            var saved = await App.Api.DecideAsync(row.Id, approved);
            _drivers = _drivers.Select(d => d.Id == saved.Id ? saved : d).ToList();
            Draw();
            Pop.Toast(approved ? $"{row.Name} can go live now" : $"{row.Name} can't go live");
        }
        catch (ApiException e) { await Pop.AskAsync("offline", "That didn't save", e.Message, "OK"); }
    }

    private async void OnApprove(object? s, EventArgs e) => await DecideAsync((DriverRow)((Button)s!).CommandParameter, true);

    private async void OnDecline(object? s, EventArgs e)
    {
        var row = (DriverRow)((Button)s!).CommandParameter;
        var text = row.Status == "APPROVED" ? "Their vehicle leaves the map right away. You can approve them again later." : "They can use the map but can't go live. You can approve them later.";
        if (await Pop.AskAsync("checking", $"{row.NoText}: {row.Name}?", text, row.NoText, "Go back", danger: true)) await DecideAsync(row, false);
    }

    private async void OnRetry(object? s, EventArgs e) => await LoadAsync();
    private async void OnBack(object? s, EventArgs e) => await Navigation.PopModalAsync();
    protected override bool OnBackButtonPressed() => Pop.TryClose() || base.OnBackButtonPressed();
}
