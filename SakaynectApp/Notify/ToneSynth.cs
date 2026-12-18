namespace SakaynectApp.Notify;

/// <summary>Generates the sound effects in code (no audio files needed): short chimes, coin, sonar, bell...</summary>
public static class ToneSynth
{
    public const int SampleRate = 22050;

    public readonly record struct Note(double Freq, int Ms, double Gain = 0.55, double GlideTo = 0, bool Bell = false, int GapMs = 0);

    public static Note[] Score(NotifySound s) => s switch
    {
        NotifySound.Chime   => new[] { new Note(523, 110), new Note(659, 110), new Note(784, 260, Bell: true) },
        NotifySound.Coin    => new[] { new Note(988, 80, 0.5), new Note(1319, 280, 0.55, Bell: true) },
        NotifySound.Ping    => new[] { new Note(880, 170, 0.5, Bell: true) },
        NotifySound.Sonar   => new[] { new Note(640, 260, 0.45, Bell: true), new Note(640, 220, 0.2, GapMs: 120, Bell: true) },
        NotifySound.Bell    => new[] { new Note(880, 480, 0.6, Bell: true), new Note(1175, 380, 0.45, GapMs: 60, Bell: true) },
        NotifySound.Pop     => new[] { new Note(420, 80, 0.5, 820) },
        NotifySound.Fanfare => new[] { new Note(523, 120), new Note(659, 120), new Note(784, 120), new Note(1047, 380, 0.6, Bell: true) },
        NotifySound.Chirp   => new[] { new Note(1800, 60, 0.4, 2400), new Note(2100, 70, 0.4, 2600, GapMs: 40) },
        NotifySound.Alert   => new[] { new Note(330, 150, 0.55), new Note(262, 220, 0.55, GapMs: 50) },
        NotifySound.Tick    => new[] { new Note(1200, 35, 0.35) },
        _ => Array.Empty<Note>()
    };

    public static short[] Render(NotifySound sound)
    {
        var buf = new List<short>();
        foreach (var n in Score(sound))
        {
            int count = n.Ms * SampleRate / 1000;
            double phase = 0;
            for (int i = 0; i < count; i++)
            {
                double k = (double)i / count;
                double f = n.GlideTo > 0 ? n.Freq + (n.GlideTo - n.Freq) * k : n.Freq;
                phase += 2 * Math.PI * f / SampleRate;
                double t = (double)i / SampleRate;
                double env = Math.Min(1.0, i / (SampleRate * 0.008)) * Math.Exp(-4.2 * k);
                double v = Math.Sin(phase);
                if (n.Bell) v = (v + 0.42 * Math.Sin(2.76 * phase) + 0.2 * Math.Sin(5.4 * phase)) / 1.6;
                buf.Add((short)(v * env * n.Gain * short.MaxValue));
            }
            int gap = n.GapMs * SampleRate / 1000;
            for (int i = 0; i < gap; i++) buf.Add(0);
        }
        return buf.ToArray();
    }
}
