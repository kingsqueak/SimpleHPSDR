using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleHPSDR.Contracts;
using SimpleHPSDR.Controls;
using SimpleHPSDR.Engine;

namespace SimpleHPSDR.ViewModels;

/// <summary>One of the extra meters: a label, a reading and a small bar.</summary>
public sealed partial class MeterCell(string label, string tip, MeterBarKind kind = MeterBarKind.Level,
    double warnAt = 2, double overAt = 2) : ObservableObject
{
    public string Label { get; } = label;
    public string Tip { get; } = tip;
    public MeterBarKind Kind { get; } = kind;
    public double WarnAt { get; } = warnAt;
    public double OverAt { get; } = overAt;
    [ObservableProperty] private string _text = "—";
    [ObservableProperty] private double _value;

    public void Set(string text, double value) => (Text, Value) = (text, value);
    public void Clear() => Set("—", 0);
}

/// <summary>
/// The extra meters, opened with the button at the left of the meter box:
/// readings the engine already sends that the main meters have no room for.
/// Receive: AGC gain, input level (SNR is a number in the signal row). Transmit: the audio chain's stages
/// in signal order (leveler, CFC, compressor, output), then reflected power
/// and AM modulation. A Hermes Lite 2 adds its PA temperature.
/// </summary>
public sealed partial class MainViewModel
{
    public ObservableCollection<MeterCell> ExpandedMeters { get; } = [];

    /// <summary>Passband SNR in dB beside the signal readings; a dash when there is none (the engine measures slice A1 only).</summary>
    [ObservableProperty] private string _snrText = "—";

    private readonly MeterCell _agcCell = new("AGC",
        "The gain the AGC is applying right now, in dB (bar: -20 to +100 dB). It falls as signals get stronger and rests "
        + "at the AGC-T setting on a quiet band. Below 0 the AGC is turning a strong signal down.");
    private readonly MeterCell _adcCell = new("INPUT",
        "Peak level of everything reaching this receiver's DSP from the radio, in dBFS, where 0 is overload (bar: -80 to 0). "
        + "It counts every signal in the receiver's bandwidth, not only the one you hear. Orange from -12 dBFS, "
        + "red from -3: add attenuation.", MeterBarKind.Level, 68.0 / 80, 77.0 / 80);
    private readonly MeterCell _lvlrCell = new("LVLR",
        "Leveler: the gain it is adding to your speech right now, in dB (bar: 0 to 20 dB). On quiet speech that is the whole "
        + "Leveler setting from Config > TX Audio; as you get louder it adds less, which is the levelling, so the bar dips on "
        + "loud syllables. A bar that never dips means your voice never gets loud enough to be levelled, and the leveler is "
        + "acting as a plain gain. Empty while you are silent. A negative number means it is turning you down: lower the mic gain. "
        + "\"off\" while the leveler is off.");
    // Leveler output peaks below this are silence: nothing for it to act on.
    private const float LevelerSpeechDbfs = -45;
    private readonly MeterCell _cfcCell = new("CFC",
        "CFC (the multi-band compressor): how far it is turning the audio down, in dB. The bar grows leftwards from the "
        + "right end, 0 to 20 dB. \"off\" while CFC is off.", MeterBarKind.Reduction);
    private readonly MeterCell _compCell = new("COMP",
        "Peak level leaving the speech compressor, in dBFS (bar: -30 to 0). The harder the compressor works, the closer "
        + "this stays to 0 between words. \"off\" while the compressor is off.");
    private readonly MeterCell _outCell = new("OUT",
        "Peak level of the finished transmit signal sent to the radio, in dBFS (bar: -30 to +3). Speech peaks should sit just "
        + "under 0, where the ALC holds them. Red above 0 means the signal is being clipped.", MeterBarKind.Level, 2, 30.0 / 33);
    private readonly MeterCell _refCell = new("REF",
        "Reflected power: watts coming back from the antenna instead of being radiated. The bar's full scale is a quarter "
        + "of the radio's rated power. Orange from a tenth of rated power (about 2:1 SWR at full power), red from a fifth.",
        MeterBarKind.Level, 0.4, 0.8);
    private readonly MeterCell _modCell = new("MOD",
        "AM modulation depth, positive and negative peaks, in percent (bar: the larger of the two, 0 to 125%). "
        + "Set the mic gain for peaks near 100%. Orange from 90%, red over 100%, where the negative peaks cut the carrier "
        + "off and splatter. Only reads while transmitting AM or SAM.", MeterBarKind.Level, 90.0 / 125, 100.0 / 125);
    private readonly MeterCell _tempCell = new("TEMP",
        "Hermes Lite 2 power amplifier temperature, in °C (bar: 20 to 60 °C). Orange from 50 °C, red from 55 °C, "
        + "where the radio starts protecting itself: give it a rest or more air.", MeterBarKind.Level, 0.75, 0.875);

    // WDSP's ALC and leveler are AGCs: with no audio each rests at its maximum
    // gain, and it lowers that gain as the level comes up. The engine's AlcGr
    // and LvlrGr fields are that applied gain (positive = boost), so what a
    // meter wants, the reduction, is the maximum gain less the reading. The
    // maximums come from the engine's state, read on connect and every poll.
    private double _alcMaxGainDb = 3, _levelerTopDb = 8;
    private bool _levelerOn = true;

    private void NoteLevelingState(StateDto s)
    {
        var lv = s.TxLeveling ?? new TxLevelingConfig();
        (_alcMaxGainDb, _levelerOn, _levelerTopDb) = (lv.AlcMaxGainDb, lv.LevelerEnabled, s.LevelerMaxGainDb);
    }

    /// <summary>How far the ALC has pulled its gain down from rest, in dB: 0 until the
    /// level reaches its threshold, then the amount over it.</summary>
    private double AlcReductionDb(TxMetersV2Frame f) =>
        float.IsFinite(f.AlcGr) && Math.Abs(f.AlcGr) < 200 ? Math.Clamp(_alcMaxGainDb - f.AlcGr, 0, 99) : 0;

    private bool _paTempSeen;
    private RxMetersV2Frame _latestRxMeters;
    private RxSignalQualityFrame _latestQuality;
    private float _latestPaTemp;
    private int _rxStripScheduled, _qualityScheduled, _tempScheduled;

    /// <summary>The extra meters are open (kept in the settings).</summary>
    public bool MetersExpanded
    {
        get => _settings.MetersExpanded;
        set
        {
            if (_settings.MetersExpanded == value) return;
            _settings.MetersExpanded = value;
            _settings.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(MetersGlyph));
            if (!value) foreach (var c in ExpandedMeters) c.Clear();
        }
    }

    public string MetersGlyph => MetersExpanded ? "▴" : "▾";

    [RelayCommand]
    private void ToggleMeters() => MetersExpanded = !MetersExpanded;

    /// <summary>Which meters apply to this radio, receive first.</summary>
    private void RebuildMeters()
    {
        List<MeterCell> want = [_agcCell, _adcCell];
        if (CanTransmit) want.AddRange([_lvlrCell, _cfcCell, _compCell, _outCell, _refCell, _modCell]);
        if (_paTempSeen) want.Add(_tempCell);
        if (want.SequenceEqual(ExpandedMeters)) return;
        ExpandedMeters.Clear();
        foreach (var c in want) ExpandedMeters.Add(c);
    }

    private void WireMeters(StationClient client)
    {
        _paTempSeen = false;
        foreach (var c in (MeterCell[])[_agcCell, _adcCell, _tempCell]) c.Clear();
        SnrText = "—";
        ClearTxStrip();
        RebuildMeters();
        client.RxMeters += f =>
        {
            if (f.RxId != ActiveRx || !MetersExpanded) return;
            _latestRxMeters = f;
            if (Interlocked.Exchange(ref _rxStripScheduled, 1) == 0)
                Dispatcher.UIThread.Post(() => { _rxStripScheduled = 0; UpdateRxStrip(_latestRxMeters); });
        };
        client.RxQuality += f =>
        {
            _latestQuality = f;
            if (Interlocked.Exchange(ref _qualityScheduled, 1) == 0)
                Dispatcher.UIThread.Post(() => { _qualityScheduled = 0; UpdateSnr(_latestQuality); });
        };
        client.PaTempC += c =>
        {
            _latestPaTemp = c;
            if (Interlocked.Exchange(ref _tempScheduled, 1) == 0)
                Dispatcher.UIThread.Post(() => { _tempScheduled = 0; UpdatePaTemp(_latestPaTemp); });
        };
    }

    // WDSP reads about -400 for a stage that isn't running.
    private static bool Live(float db) => float.IsFinite(db) && db > -200;
    private static double Span(double v, double lo, double hi) => Math.Clamp((v - lo) / (hi - lo), 0, 1);

    private void UpdateRxStrip(RxMetersV2Frame f)
    {
        if (!MetersExpanded || f.RxId != ActiveRx) return;
        if (Live(f.AgcGain) && f.AgcGain < 200) _agcCell.Set($"{f.AgcGain:+0;−0;0} dB", Span(f.AgcGain, -20, 100));
        else _agcCell.Clear();
        if (Live(f.AdcPk)) _adcCell.Set($"{f.AdcPk:0} dBFS", Span(f.AdcPk, -80, 0));
        else _adcCell.Clear();
    }

    private void UpdateSnr(RxSignalQualityFrame f)
    {
        // The engine measures its first receiver only: nothing to show for another slice.
        SnrText = f.RxId == ActiveRx && f.IsValid ? $"{Math.Clamp(f.SnrDb, 0, 99):0}" : "—";
    }

    private void UpdatePaTemp(float c)
    {
        if (!float.IsFinite(c) || c is <= -40 or > 150) return;
        if (!_paTempSeen) { _paTempSeen = true; RebuildMeters(); }
        if (MetersExpanded) _tempCell.Set($"{c:0} °C", Span(c, 20, 60));
    }

    /// <summary>The transmit stages, from the frame the main meters use.</summary>
    private void UpdateTxStrip(TxMetersV2Frame f)
    {
        if (!MetersExpanded) return;
        // The gain the leveler is adding while there is speech to add it to:
        // its setting on quiet speech, less as it backs off on loud speech.
        // Nothing in silence, where the gain only rests at the setting.
        if (!_levelerOn) _lvlrCell.Set("off", 0);
        else if (Live(f.LvlrPk) && f.LvlrPk > LevelerSpeechDbfs && float.IsFinite(f.LvlrGr) && Math.Abs(f.LvlrGr) < 100)
            _lvlrCell.Set($"{f.LvlrGr:+0.0;−0.0;0.0} dB", Span(f.LvlrGr, 0, 20));
        else _lvlrCell.Set("0 dB", 0);
        if (Live(f.CfcPk) && float.IsFinite(f.CfcGr) && Math.Abs(f.CfcGr) < 100)
            _cfcCell.Set(f.CfcGr >= 0.5 ? $"−{f.CfcGr:0} dB" : "0 dB", Span(f.CfcGr, 0, 20));
        else _cfcCell.Set("off", 0);
        if (Live(f.CompPk)) _compCell.Set($"{f.CompPk:0} dBFS", Span(f.CompPk, -30, 0));
        else _compCell.Set("off", 0);
        if (Live(f.OutPk)) _outCell.Set($"{f.OutPk:0.0} dBFS", Span(f.OutPk, -30, 3));
        else _outCell.Clear();
        double refW = Math.Max(0, f.RefWatts) * Math.Pow(10, _settings.PowerMeterTrimDb / 10);
        _refCell.Set(refW < 10 ? $"{refW:0.0} W" : $"{refW:0} W", Span(refW, 0, PowerScaleWatts / 4));
        if (TxSlice().Mode is RxMode.AM or RxMode.SAM)
            _modCell.Set($"+{f.AmModPosPct:0} −{f.AmModNegPct:0}%", Span(Math.Max(f.AmModPosPct, f.AmModNegPct), 0, 125));
        else _modCell.Clear();
    }

    private void ClearTxStrip()
    {
        foreach (var c in (MeterCell[])[_lvlrCell, _cfcCell, _compCell, _outCell, _refCell, _modCell]) c.Clear();
    }
}
