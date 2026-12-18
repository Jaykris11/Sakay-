namespace SakaynectApp.Notify;

/// <summary>
/// Central dispatcher. Everything in the app that wants to tell the user something calls
/// NotifyService.Instance.Emit(...). It decides (in one place) what the user sees, hears and feels,
/// and it throttles so busy moments (many commuters at a TODA) never become a wall of chimes.
/// </summary>
public sealed class NotifyService
{
    public static NotifyService Instance { get; } = new();
    private NotifyService() { }

    // ---- wiring (set by HomePage) ----
    public NotifyRole Role { get; set; } = NotifyRole.Commuter;
    public NotifyBannerHost? Host { get; set; }
    public Func<string, Task>? MapJs { get; set; }

    // ---- user settings (Profile tab) ----
    public bool Enabled { get => Preferences.Get("nfy_on", true); set => Preferences.Set("nfy_on", value); }
    public bool SoundOn { get => Preferences.Get("nfy_sound", true); set => Preferences.Set("nfy_sound", value); }
    public bool HapticOn { get => Preferences.Get("nfy_haptic", true); set => Preferences.Set("nfy_haptic", value); }
    public bool VoiceOn { get => Preferences.Get("nfy_voice", true); set => Preferences.Set("nfy_voice", value); }

    // ---- anti-spam state ----
    private readonly object _gate = new();
    private readonly Dictionary<string, long> _lastByKey = new();
    private long _lastSound, _lastLoudSound, _lastHaptic, _lastVoice;
    private readonly Dictionary<string, List<(NotifySpec spec, NotifyPayload p)>> _pending = new();

    public void Emit(NotifyEvent ev, NotifyPayload? payload = null)
    {
        try
        {
            if (!Enabled) return;
            var spec = NotifyMatrix.Get(ev);
            if (spec.Role != NotifyRole.Both && spec.Role != Role) return;
            var p = payload ?? new NotifyPayload();

            if (spec.Group != null) { Coalesce(spec, p); return; }   // cooldown is applied once per merged batch
            if (!PassCooldown(spec, p)) return;
            Dispatch(spec, p);
        }
        catch { }
    }

    private bool PassCooldown(NotifySpec spec, NotifyPayload p)
    {
        if (spec.CooldownMs <= 0) return true;
        long now = Environment.TickCount64;
        string key = $"{spec.Event}:{p.Key}";
        lock (_gate)
        {
            if (_lastByKey.TryGetValue(key, out var last) && now - last < spec.CooldownMs) return false;
            _lastByKey[key] = now;
            return true;
        }
    }

    /// <summary>Quick toast helper for simple feedback ("Seat held", errors...).</summary>
    public void Toast(string title, string body = "", bool error = false)
        => Emit(error ? NotifyEvent.Error : NotifyEvent.Info, new NotifyPayload { Title = title, Body = body, Key = title });

    // Several events of the same group inside ~0.9 s become ONE banner and ONE sound.
    private void Coalesce(NotifySpec spec, NotifyPayload p)
    {
        bool first;
        lock (_gate)
        {
            if (!_pending.TryGetValue(spec.Group!, out var list)) _pending[spec.Group!] = list = new();
            list.Add((spec, p));
            first = list.Count == 1;
        }
        if (!first) return;
        _ = Task.Run(async () =>
        {
            await Task.Delay(900);
            List<(NotifySpec spec, NotifyPayload p)> batch;
            lock (_gate) { batch = _pending[spec.Group!]; _pending.Remove(spec.Group!); }
            var last = batch[^1].p;
            if (batch.Count > 1 && last.Plural != null)
                last = new NotifyPayload { Title = last.Title, Body = last.Plural(batch.Count), Key = last.Key, MapFx = last.MapFx };
            if (PassCooldown(spec, last)) Dispatch(spec, last);
        });
    }

    private void Dispatch(NotifySpec spec, NotifyPayload p)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try
            {
                if (SoundOn && spec.Sound != NotifySound.None && AllowSound(spec.Priority))
                    SoundPlayer.Play(spec.Sound);

                if (HapticOn && spec.Haptic != NotifyHaptic.None && AllowHaptic(spec.Priority))
                    _ = HapticPlayer.PlayAsync(spec.Haptic);

                if (VoiceOn && spec.Voice && !string.IsNullOrWhiteSpace(p.VoiceText) && AllowVoice())
                    _ = SpeakAsync(p.VoiceText!);

                if (spec.Banner && Host != null)
                {
                    // ambient toasts never pile up: skip when the screen already has two banners
                    if (!(spec.Priority == NotifyPriority.Ambient && Host.VisibleCount >= 2))
                    {
                        Host.Show(new BannerModel
                        {
                            Key = $"{spec.Event}:{p.Key}",
                            Title = p.Title,
                            Body = p.Body,
                            Icon = spec.Icon,
                            Accent = p.Accent ?? spec.Accent,
                            Priority = spec.Priority,
                            Role = Role,
                            DurationMs = NotifyMatrix.DurationFor(spec.Priority),
                            Sticky = spec.Sticky,
                            ActionLabel = p.ActionLabel,
                            Action = p.Action,
                            LiveBody = p.LiveBody
                        });
                    }
                }

                if (!string.IsNullOrWhiteSpace(p.MapFx) && MapJs != null)
                    await MapJs(p.MapFx!);
            }
            catch { }
        });
    }

    // Sounds: urgent may interrupt after 250 ms, standard needs 700 ms, ambient 1.8 s and never right after a loud one.
    private bool AllowSound(NotifyPriority pr)
    {
        long now = Environment.TickCount64;
        lock (_gate)
        {
            long minGap = pr switch { NotifyPriority.Urgent => 250, NotifyPriority.Standard => 700, _ => 1800 };
            if (now - _lastSound < minGap) return false;
            if (pr == NotifyPriority.Ambient && now - _lastLoudSound < 3000) return false;
            _lastSound = now;
            if (pr != NotifyPriority.Ambient) _lastLoudSound = now;
            return true;
        }
    }

    private bool AllowHaptic(NotifyPriority pr)
    {
        long now = Environment.TickCount64;
        lock (_gate)
        {
            if (pr != NotifyPriority.Urgent && now - _lastHaptic < 450) return false;
            _lastHaptic = now;
            return true;
        }
    }

    private bool AllowVoice()
    {
        long now = Environment.TickCount64;
        lock (_gate)
        {
            if (now - _lastVoice < 6000) return false;
            _lastVoice = now;
            return true;
        }
    }

    private static async Task SpeakAsync(string text)
    {
        try
        {
            var locales = await TextToSpeech.Default.GetLocalesAsync();
            var fil = locales.FirstOrDefault(l => l.Language == "fil" || l.Language == "tl");
            await TextToSpeech.Default.SpeakAsync(text, new SpeechOptions { Locale = fil });
        }
        catch { }
    }
}
