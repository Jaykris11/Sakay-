using Microsoft.Extensions.Logging;

namespace SakaynectApp;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>().ConfigureFonts(f =>
        {
            f.AddFont("Barlow-Regular.ttf", "Body");
            f.AddFont("Barlow-Medium.ttf", "Medium");
            f.AddFont("Barlow-SemiBold.ttf", "SemiBold");
            f.AddFont("Barlow-Bold.ttf", "Bold");
            f.AddFont("BarlowCondensed-SemiBold.ttf", "Sign");
        });

        // the design draws its own field borders
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("Komyut", (h, _) =>
        {
#if ANDROID
            h.PlatformView.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
#elif WINDOWS
            h.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
        });

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
