using System.Collections.Concurrent;
#if ANDROID
using Android.Media;
#endif
#if WINDOWS
using System.Runtime.InteropServices;
#endif

namespace SakaynectApp.Notify;

/// <summary>Plays the synthesized tones. Android = AudioTrack, Windows = beeps. Never throws.</summary>
public static class SoundPlayer
{
    private static readonly ConcurrentDictionary<NotifySound, short[]> Cache = new();

    public static void Play(NotifySound sound)
    {
        if (sound == NotifySound.None) return;
        try
        {
#if ANDROID
            var data = Cache.GetOrAdd(sound, ToneSynth.Render);
            if (data.Length == 0) return;
            _ = Task.Run(async () =>
            {
                AudioTrack? track = null;
                try
                {
                    var attrs = new AudioAttributes.Builder()!
                        .SetUsage(AudioUsageKind.Media)!
                        .SetContentType(AudioContentType.Sonification)!
                        .Build()!;
                    var fmt = new AudioFormat.Builder()!
                        .SetEncoding(Android.Media.Encoding.Pcm16bit)!
                        .SetSampleRate(ToneSynth.SampleRate)!
                        .SetChannelMask(ChannelOut.Mono)!
                        .Build()!;
                    track = new AudioTrack.Builder()!
                        .SetAudioAttributes(attrs)!
                        .SetAudioFormat(fmt)!
                        .SetBufferSizeInBytes(data.Length * 2)!
                        .SetTransferMode(AudioTrackMode.Static)!
                        .Build();
                    track.Write(data, 0, data.Length);
                    track.Play();
                    await Task.Delay(data.Length * 1000 / ToneSynth.SampleRate + 200);
                }
                catch { }
                finally { try { track?.Release(); } catch { } }
            });
#elif WINDOWS
            _ = Task.Run(() =>
            {
                try
                {
                    foreach (var n in ToneSynth.Score(sound))
                    {
                        Beep((uint)Math.Clamp(n.Freq, 37, 32000), (uint)n.Ms);
                        if (n.GapMs > 0) Thread.Sleep(n.GapMs);
                    }
                }
                catch { }
            });
#endif
        }
        catch { }
    }

#if WINDOWS
    [DllImport("kernel32.dll")]
    private static extern bool Beep(uint frequency, uint duration);
#endif
}
