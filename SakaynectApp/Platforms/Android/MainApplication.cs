using Android.App;
using Android.Runtime;

namespace SakaynectApp;

#if DEBUG
[Application(UsesCleartextTraffic = true)]   // local backend over http; release builds are https only
#else
[Application(UsesCleartextTraffic = false)]
#endif
public class MainApplication : MauiApplication
{
    public MainApplication(IntPtr handle, JniHandleOwnership ownership)
        : base(handle, ownership)
    {
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
