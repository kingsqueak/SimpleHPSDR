using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleHPSDR.Contracts;

namespace SimpleHPSDR.ViewModels;

/// <summary>One of the engine's six CW macros.</summary>
public sealed partial class CwMacro(int number, string text, Action changed) : ObservableObject
{
    public int Number { get; } = number;
    [ObservableProperty] private string _text = text;
    public string Label => string.IsNullOrWhiteSpace(Text) ? $"{Number}" : Text.Length > 14 ? Text[..14] + "…" : Text;
    partial void OnTextChanged(string value)
    {
        OnPropertyChanged(nameof(Label));
        changed();
    }
}

/// <summary>
/// CW: the engine keeps the settings and does the keying. A paddle or key on
/// the radio works by itself; text only goes out when the operator sends it,
/// and Stop or any unkey drops the rest. Settings are sent as patches.
/// </summary>
public sealed partial class MainViewModel
{
    public static string[] CwKeyerNames { get; } = ["Straight key", "Iambic A", "Iambic B"];

    public bool ModeIsCw => Mode is RxMode.CWL or RxMode.CWU;

    [ObservableProperty] private int _cwWpm = 20;
    [ObservableProperty] private int _cwKeyerIndex = 2;
    [ObservableProperty] private int _cwSidetoneHz = 600;
    [ObservableProperty] private double _cwSidetoneDb = -20;
    [ObservableProperty] private bool _cwBreakIn = true;
    [ObservableProperty] private int _cwHangMs = 300;
    [ObservableProperty] private int _cwWeight = 50;
    [ObservableProperty] private bool _cwPaddleReverse;
    [ObservableProperty] private int _cwFarnsworthWpm;   // 0 is off

    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(SendCwTextCommand))] private string _cwSendText = "";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CwStateText))] private bool _cwSending;
    [ObservableProperty] private string _cwSendingText = "";
    [ObservableProperty] private bool _cwDecoderOn;
    [ObservableProperty] private string _cwDecodedText = "";
    [ObservableProperty] private string _cwDecodedInfo = "";
    public ObservableCollection<CwMacro> CwMacros { get; } = [];

    public string CwWpmText => $"{CwWpm} WPM";
    public string CwStateText => CwSending ? "Sending" : "Ready";

    private bool _applyingCw;
    // Set once the engine's CW settings (macros included) have been read; until
    // then a change would send defaults and an empty macro list over them.
    private bool _cwLoaded;
    private int _cwAbortSeq;
    private int _cwSeq;
    private Latest<int>? _cwSender;
    private const int MaxDecodedChars = 4000;

    private async Task LoadCwAsync()
    {
        await Try(async () =>
        {
            var s = await _client!.GetCwSettingsAsync();
            _cwAbortSeq = await _client.GetCwAbortSeqAsync();
            ShowCwSettings(s);
        });
    }

    private void ShowCwSettings(CwSettingsDto s)
    {
        _applyingCw = true;
        CwWpm = s.Wpm;
        CwKeyerIndex = (int)s.KeyerMode;
        CwSidetoneHz = s.SidetoneHz;
        CwSidetoneDb = s.SidetoneGainDb;
        CwBreakIn = s.BreakIn;
        CwHangMs = s.HangMs;
        CwWeight = s.Weight;
        CwPaddleReverse = s.PaddleReverse;
        CwFarnsworthWpm = s.FarnsworthWpm ?? 0;
        // Rows being edited stay; only a change from elsewhere replaces them.
        if (CwMacros.Count != s.Macros.Length || !CwMacros.Select(m => m.Text).SequenceEqual(s.Macros))
        {
            CwMacros.Clear();
            for (int i = 0; i < s.Macros.Length; i++) CwMacros.Add(new CwMacro(i + 1, s.Macros[i], SendCwSettings));
        }
        _applyingCw = false;
        _cwLoaded = true;
        OnPropertyChanged(nameof(CwWpmText));
    }

    private void SendCwSettings()
    {
        if (_applyingCw || !_cwLoaded || !IsConnected) return;
        _cwSender ??= new Latest<int>(async _ =>
        {
            int pitch = CwSidetoneHz;
            await Try(() => _client!.SetCwSettingsAsync(new CwSettingsSetRequest(
                Wpm: CwWpm, FarnsworthWpm: CwFarnsworthWpm, Macros: [.. CwMacros.Select(m => m.Text)],
                SidetoneGainDb: CwSidetoneDb, SidetoneHz: pitch, KeyerMode: (CwKeyerMode)CwKeyerIndex,
                BreakIn: CwBreakIn, HangMs: CwHangMs, Weight: CwWeight, PaddleReverse: CwPaddleReverse)));
            if (pitch != _cwPitchFollowed) await Try(FollowCwPitchAsync);
        });
        _cwSender.Send(++_cwSeq);
    }

    // The pitch the filters on screen were last read at.
    private int _cwPitchFollowed = CwDefaults.PitchHz;

    /// <summary>The engine moves the CW filters (and its preset table) with the pitch, and
    /// the app only reads the engine's state when it asks: read it again, so the filter
    /// edges, the slices and the filter buttons show where the filters are now.</summary>
    private async Task FollowCwPitchAsync()
    {
        if (!IsConnected) return;
        var s = await _client!.GetStateAsync();
        _cwPitch = s.CwPitchHz > 0 ? s.CwPitchHz : CwDefaults.PitchHz;
        _cwPitchFollowed = _cwPitch;
        UpdateSlices(s);
        var a = ActiveOf(s);
        FilterLowHz = a.Low;
        FilterHighHz = a.High;
        if (ModeIsCw) await LoadFilterSlotsAsync(Mode, a.Preset);
    }

    private async void OnCwPitchChanged(int value)
    {
        // The dial line moves at once; the filters follow when the engine has moved them.
        _cwPitch = Math.Clamp(value, 200, 1200);
        if (!_applyingCw) { SendCwSettings(); return; }
        // Changed somewhere else (another window or client). The engine announces the
        // settings just before it applies them, so give it a moment.
        if (!_cwLoaded || !IsConnected) return;
        await Task.Delay(300);
        await Try(FollowCwPitchAsync);
    }

    partial void OnCwWpmChanged(int value)
    {
        OnPropertyChanged(nameof(CwWpmText));
        SendCwSettings();
    }
    partial void OnCwKeyerIndexChanged(int value) => SendCwSettings();
    partial void OnCwSidetoneHzChanged(int value) => OnCwPitchChanged(value);
    partial void OnCwSidetoneDbChanged(double value) => SendCwSettings();
    partial void OnCwBreakInChanged(bool value) => SendCwSettings();
    partial void OnCwHangMsChanged(int value) => SendCwSettings();
    partial void OnCwWeightChanged(int value) => SendCwSettings();
    partial void OnCwPaddleReverseChanged(bool value)
    {
        SendCwSettings();
        _ditDown = _dahDown = false;   // a held arrow changes meaning, so let it go
    }
    partial void OnCwFarnsworthWpmChanged(int value) => SendCwSettings();

    /// <summary>The wheel over the WPM button.</summary>
    public void NudgeCwWpm(int clicks) => CwWpm = Math.Clamp(CwWpm + clicks, 5, 50);

    private bool CanSendCw() => !string.IsNullOrWhiteSpace(CwSendText);

    [RelayCommand(CanExecute = nameof(CanSendCw))]
    private async Task SendCwTextAsync()
    {
        var text = CwSendText.Trim();
        if (await SendCwAsync(text)) CwSendText = "";
    }

    [RelayCommand]
    private Task SendCwMacroAsync(CwMacro? macro) =>
        string.IsNullOrWhiteSpace(macro?.Text) ? Task.CompletedTask : SendCwAsync(macro.Text.Trim());

    private async Task<bool> SendCwAsync(string text)
    {
        if (!IsConnected || !ModeIsCw)
        {
            Status = "Switch to CWL or CWU to send CW.";
            return false;
        }
        try
        {
            await _client!.SendCwAsync(text, _cwAbortSeq);
            return true;
        }
        catch (Exception ex)
        {
            Status = $"CW not sent: {ex.Message}";
            return false;
        }
    }

    [RelayCommand]
    private Task StopCwAsync() => Try(async () => _cwAbortSeq = await _client!.AbortCwAsync());

    [RelayCommand]
    private void ClearCwDecoded()
    {
        _cwDecodedRaw = "";
        CwDecodedText = "";
    }

    /// <summary>The main window's spectrum for a slice: strongest signal between two
    /// frequencies, at least so many dB over the noise, or null.</summary>
    public Func<int, long, long, double, double?>? FindSignalHz { get; set; }

    /// <summary>CWT: tune so the strongest signal in or near the passband lands on the
    /// CW pitch. In CW the dial is the received carrier, so that's tuning onto it.
    /// The signal is measured on the engine's fine spectrum (1 to 4 Hz a bin) when
    /// that is there; the panadapter's bins are tens of Hz wide at a wide span, which
    /// left the station that far off the pitch.</summary>
    [RelayCommand]
    private async Task CwTune()
    {
        if (!IsConnected) return;
        if (!ModeIsCw) { Status = "CWT works in CWU or CWL."; return; }
        long? found = null;
        if (await FetchCwFineSpectrumAsync() is { } fine
            && CwSignalOffsetHz(fine.Db, fine.RateHz, Mode, _cwPitch, FilterLowHz, FilterHighHz, 10) is { } off)
            found = VfoHz + (long)Math.Round(off);
        if (found is null)
        {
            int shift = CwShift(Mode);
            long lo = Math.Min(FilterLowHz + shift, -250), hi = Math.Max(FilterHighHz + shift, 250);
            if (FindSignalHz?.Invoke(ActiveRx, VfoHz + lo, VfoHz + hi, 10) is { } hz) found = (long)Math.Round(hz);
        }
        if (found is not { } target)
        {
            Status = "CWT: no CW signal in or near the passband.";
            return;
        }
        long delta = target - VfoHz;
        if (Math.Abs(delta) < 3) { Status = "CWT: already on the signal."; return; }
        TuneTo(VfoHz + delta);
        Status = $"CWT: moved {delta:+0;-0} Hz onto the signal.";
    }

    /// <summary>The engine's fine spectrum for CWT, whether or not the close-up is set to
    /// show it. The engine starts it on the first request and has nothing for a second or
    /// so, so this asks again for up to 2.5 s; after that CWT uses the panadapter.</summary>
    private async Task<(int RateHz, float[] Db)?> FetchCwFineSpectrumAsync()
    {
        if (_client is not { } c) return null;
        try
        {
            for (int i = 0; i < 10 && IsConnected; i++)
            {
                if (await c.GetCloseUpAsync(ActiveRx, 8192) is { } got) return got;
                await Task.Delay(250);
            }
        }
        catch (Exception e) when (e is SimpleHPSDR.Engine.StationException or HttpRequestException or TaskCanceledException) { }
        return null;
    }

    /// <summary>How far the dial is from the strongest CW signal in or near the passband,
    /// from the engine's close-up spectrum: bins low to high, the middle one 0 Hz of audio,
    /// so a carrier on the dial is at +pitch in CWU and -pitch in CWL. Null when nothing
    /// stands the given dB over the noise there.</summary>
    internal static double? CwSignalOffsetHz(float[] db, int rateHz, RxMode mode, int pitchHz,
        int filterLowHz, int filterHighHz, double minAboveNoiseDb)
    {
        int n = db.Length;
        if (n < 16 || rateHz <= 0 || mode is not (RxMode.CWU or RxMode.CWL)) return null;
        double hzPerBin = (double)rateHz / n;
        int side = mode == RxMode.CWL ? -1 : 1;
        // The passband, and at least 250 Hz either side of the pitch.
        double lo = Math.Min(Math.Min(filterLowHz, filterHighHz), side * pitchHz - 250);
        double hi = Math.Max(Math.Max(filterLowHz, filterHighHz), side * pitchHz + 250);
        int a = Math.Clamp((int)Math.Ceiling(lo / hzPerBin + n / 2.0), 1, n - 2);
        int b = Math.Clamp((int)Math.Floor(hi / hzPerBin + n / 2.0), 1, n - 2);
        if (b - a < 4) return null;
        int best = a;
        for (int i = a; i <= b; i++) if (db[i] > db[best]) best = i;
        // Noise: the median over 3 kHz around the window, which keyed carriers barely move.
        int pad = (int)(1500 / hzPerBin);
        int na = Math.Max(0, a - pad), nb = Math.Min(n - 1, b + pad);
        var sorted = db[na..(nb + 1)];
        Array.Sort(sorted);
        if (db[best] < sorted[sorted.Length / 2] + minAboveNoiseDb) return null;
        // Parabola through the peak and its neighbours, in dB.
        double l = db[best - 1], c = db[best], r = db[best + 1];
        double den = l - 2 * c + r;
        double frac = den < 0 ? Math.Clamp(0.5 * (l - r) / den, -0.5, 0.5) : 0;
        double audioHz = (best + frac - n / 2.0) * hzPerBin;
        return audioHz - side * pitchHz;
    }

    partial void OnCwDecoderOnChanged(bool value)
    {
        if (_settings.CwDecoderOn != value)
        {
            _settings.CwDecoderOn = value;
            _settings.Save();
        }
        if (IsConnected) _ = Try(() => _client!.SetCwDecoderAsync(value));
        UpdateDeepCw();
    }

    private void OnCwStatus(CwEngineStatusFrame f)
    {
        _cwAbortSeq = f.AbortSeq;
        CwSending = f.State != CwEngineState.Idle;
        CwSendingText = CwSending ? f.Text : "";
        if (f.Reason is { Length: > 0 } reason) Status = $"CW: {reason}";
    }

    private void OnCwDecoded(CwDecodedTextFrame f)
    {
        if (f.Receiver != ActiveRx) return;
        if (!DeepCwSelected) AppendCwDecoded(f.Text);   // with DeepCW chosen, only its speed and pitch are used
        (_cwInfoWpm, _cwInfoPitch) = (f.Wpm, f.PitchHz);
        ShowCwDecoderInfo();
    }
}
