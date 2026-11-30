using SimpleHPSDR.Contracts;

namespace SimpleHPSDR.ViewModels;

/// <summary>Public doors onto helpers the G2 front panel already uses, for the
/// retro layout's keys (Views/RetroMainView.Wiring.cs). They call the existing
/// code and change nothing about what it does.</summary>
public sealed partial class MainViewModel
{
    /// <summary>The panel's B: pan A's second slice (A2), or with one slice per
    /// panadapter, B1. The same B as the G2 panel's A > B and SWAP keys.</summary>
    public static int SecondSlice => PanelSliceB;

    /// <summary>A=B: copy one slice's frequency to another (turning it on if
    /// needed), staying on the slice in use.</summary>
    public Task CopySliceToAsync(int from, int to) => CopySliceAsync(from, to);

    /// <summary>One filter button wider (-1) or narrower (+1) for the current mode.</summary>
    public void StepFilterPreset(int by) => StepFilter(by);

    /// <summary>A slice's own AF trim in dB (its volume slider's value).</summary>
    public double SliceAfDb(int rx) => rx is >= 0 and < MaxSlices ? _sliceAfRows[rx]?.Value ?? 0 : 0;

    /// <summary>Nudge a slice's AF trim, as the G2 panel's A/B AF knobs do.</summary>
    public void NudgeSliceAfDb(int rx, double delta) { if (rx is >= 0 and < MaxSlices) NudgeSliceAf(rx, delta); }

    /// <summary>The filter button in use (F1 to F5), or "" for a custom filter.</summary>
    public string FilterSlotName => Filters.FirstOrDefault(f => f.IsSelected)?.SlotName ?? "";

    // ---- transmit meters as numbers ----------------------------------------
    // The other layouts show SWR and ALC as text; the retro panel's bar meters
    // need the numbers. Set with the text in UpdateTxMeters, reset with it.

    /// <summary>SWR while transmitting, or 0 with no reading.</summary>
    public double TxSwr { get; private set; }

    /// <summary>ALC gain reduction in dB while transmitting.</summary>
    public double TxAlcDb { get; private set; }

    /// <summary>Roughly how many dB the speech compressor is taking off the
    /// peaks: its input peak plus its gain, less its output peak. 0 with the
    /// compressor off. An estimate, for the retro panel's COMP meter.</summary>
    public double TxCompDb { get; private set; }

    // WDSP reports a bypassed stage at about -400 dBFS.
    private const float BypassedDbfs = -200;

    private void NoteTxMeterNumbers(TxMetersV2Frame f)
    {
        TxSwr = f.Swr is > 0.9f and < 100 ? f.Swr : 0;
        TxAlcDb = Math.Max(0, f.AlcGr);
        float input = f.CfcPk > BypassedDbfs ? f.CfcPk : f.LvlrPk;
        TxCompDb = CompressorOn && f.CompPk > BypassedDbfs && input > BypassedDbfs
            ? Math.Max(0, input + CompressorGainDb - f.CompPk) : 0;
    }

    private void ClearTxMeterNumbers() => TxSwr = TxAlcDb = TxCompDb = 0;

    // ---- speech compressor (the panel's PROC key and PROCESSOR IN knob) ----
    // Config > TX Audio holds the same two settings; this reads them from the
    // engine and sends only those two back, the rest of the leveling as it is.

    /// <summary>The speech compressor is on (as last read or set here).</summary>
    public bool CompressorOn { get; private set; }

    /// <summary>The compressor's gain, 0 to 20 dB.</summary>
    public double CompressorGainDb { get; private set; }

    public const double CompressorMaxDb = 20;
    private Latest<(bool On, double GainDb)>? _compressorSender;

    /// <summary>Read the compressor's switch and gain from the engine.</summary>
    public Task LoadCompressorAsync() => !IsConnected ? Task.CompletedTask : Try(async () =>
    {
        var lv = (await _client!.GetStateAsync()).TxLeveling ?? new TxLevelingConfig();
        ShowCompressor(lv.CompressorEnabled, lv.CompressorGainDb);
    });

    /// <summary>Turn the compressor on or off and set its gain.</summary>
    public void SetCompressor(bool on, double gainDb)
    {
        if (!IsConnected) return;
        ShowCompressor(on, Math.Clamp(Math.Round(gainDb, 1), 0, CompressorMaxDb));
        (_compressorSender ??= new Latest<(bool On, double GainDb)>(c => Try(async () =>
        {
            var was = (await _client!.GetStateAsync()).TxLeveling ?? new TxLevelingConfig();
            await _client.SetTxLevelingAsync(was with { CompressorEnabled = c.On, CompressorGainDb = c.GainDb });
        }))).Send((CompressorOn, CompressorGainDb));
    }

    private void ShowCompressor(bool on, double gainDb)
    {
        CompressorOn = on;
        CompressorGainDb = gainDb;
        OnPropertyChanged(nameof(CompressorOn));
        OnPropertyChanged(nameof(CompressorGainDb));
    }

    // ---- voice keyer ----

    /// <summary>The first voice keyer slot is playing (the panel's VOICE key).</summary>
    public bool VoiceKeyer1Playing => VoiceKeyerSlots.Count > 0 && VoiceKeyerSlots[0].IsPlaying;

    // ---- monitor ----

    /// <summary>Set both monitor switches at once, sent as one request (as
    /// <see cref="CycleMonitor"/> does).</summary>
    public void SetMonitorModes(bool preview, bool onTransmit)
    {
        bool applying = _applyingMonitor;
        _applyingMonitor = true;
        try { (MonitorPreview, MonitorOnTransmit) = (preview, onTransmit); }
        finally { _applyingMonitor = applying; }
        SendMonitor();
    }
}
