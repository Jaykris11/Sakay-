namespace SakaynectApp.Notify;

/// <summary>Vibration patterns (tap, double pulse, urgency buzz, heavy double, rhythmic beacon). Never throws.</summary>
public static class HapticPlayer
{
    private static CancellationTokenSource? _pulse;

    private static int[] Pattern(NotifyHaptic h) => h switch
    {
        NotifyHaptic.Tap => new[] { 30 },
        NotifyHaptic.Double => new[] { 45, 70, 45 },
        NotifyHaptic.Urgent => new[] { 90, 60, 90, 60, 180 },
        NotifyHaptic.Heavy => new[] { 150, 90, 150 },
        NotifyHaptic.Pulse => new[] { 30 },
        _ => Array.Empty<int>()
    };

    public static async Task PlayAsync(NotifyHaptic h)
    {
        try
        {
            var p = Pattern(h);
            for (int i = 0; i < p.Length; i++)
            {
                if (i % 2 == 0) Buzz(p[i]);
                else await Task.Delay(p[i]);
            }
            if (h == NotifyHaptic.Pulse) StartPulse(TimeSpan.FromSeconds(8));
        }
        catch { }
    }

    /// <summary>Rhythmic beacon while the commuter is waving.</summary>
    public static void StartPulse(TimeSpan duration)
    {
        StopPulse();
        var cts = _pulse = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            var end = DateTime.UtcNow + duration;
            try
            {
                while (!cts.IsCancellationRequested && DateTime.UtcNow < end)
                {
                    Buzz(25);
                    await Task.Delay(650, cts.Token);
                }
            }
            catch { }
        });
    }

    public static void StopPulse()
    {
        try { _pulse?.Cancel(); } catch { }
        _pulse = null;
    }

    private static void Buzz(int ms)
    {
        try
        {
            if (ms <= 35 && HapticFeedback.Default.IsSupported)
                HapticFeedback.Default.Perform(HapticFeedbackType.Click);
            else if (Vibration.Default.IsSupported)
                Vibration.Default.Vibrate(TimeSpan.FromMilliseconds(ms));
        }
        catch { }
    }
}
