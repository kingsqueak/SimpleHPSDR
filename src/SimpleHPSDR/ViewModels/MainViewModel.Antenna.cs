using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SimpleHPSDR.Contracts;

namespace SimpleHPSDR.ViewModels;

/// <summary>The TX and RX antenna boxes beside the VFO: the current band's
/// antenna routing, the same setting as Configuration > Antennas.</summary>
public sealed partial class MainViewModel
{
    /// <summary>One button for both: "ANT1", or "TX1 RX2" when they differ
    /// ("TX1 RX2 jack" when RX is the Rx2 jack, which is not ANT2),
    /// plus "A2:Rx2 jack" beside each on-slice listening on the Rx2 jack.</summary>
    public string AntennaText
    {
        get
        {
            string text = TxAntLabel == RxAntLabel ? TxAntLabel
                : RxAntLabel == Rx2Label ? $"TX{TxAntLabel.Replace("ANT", "")} RX2 jack"
                : $"TX{TxAntLabel.Replace("ANT", "")} RX{RxAntLabel.Replace("ANT", "")}";
            var jack = JackSlices();
            return jack.Count == 0 ? text
                : text + " " + string.Join(" ", jack.Select(SliceLabel)) + ":Rx2 jack";
        }
    }
    public bool AntennasDiffer => TxAntLabel != RxAntLabel || JackSlices().Count > 0;
    partial void OnTxAntLabelChanged(string value) => NotifyAntennaText();
    partial void OnRxAntLabelChanged(string value) => NotifyAntennaText();
    partial void OnHasRx2JackChanged(bool value)
    {
        SyncRx2Choice();
        ShowAntennasForBand();
        OnPropertyChanged(nameof(HasDiversity));
        CheckAttSource();   // WantsJack depends on the jack being there
    }

    /// <summary>The on-slices (past A1) listening on the Rx2 jack.</summary>
    private List<int> JackSlices() =>
        [.. Enumerable.Range(1, MaxSlices - 1).Where(i => ShowSliceInput(i) && WantsJack(i))];

    private void NotifyAntennaText()
    {
        OnPropertyChanged(nameof(AntennaText));
        OnPropertyChanged(nameof(AntennasDiffer));
        OnPropertyChanged(nameof(ShowB1Input));
        OnPropertyChanged(nameof(B1InputLabel));
    }

    // ---- Slice inputs: the main antenna (ADC0) or the Rx2 jack (ADC1) ----
    // Every slice hears the main antenna by default. On a Protocol 2 radio with
    // two ADCs the second one has its own jack (Rx2 on the back panel), and any
    // slice can listen there instead, e.g. on a receive-only antenna.
    // The engine forgets the choice on reconnect, so the app keeps it and puts
    // it back whenever the engine's slice differs. A1's choice is the RX
    // antenna menu's RX2, kept per band like ANT1 to ANT3 (the app keeps it:
    // the engine's per-band table only knows the three relays). B1's is saved
    // too: it is RX2's, the setting that predates per-slice inputs.

    /// <summary>The connected radio has an Rx2 jack the slices can use.</summary>
    [ObservableProperty]
    private bool _hasRx2Jack;

    /// <summary>Each slice's wanted input: false = main antenna, true = Rx2
    /// jack. Slice 0 (A1) is not kept here: it follows its band's RX antenna.</summary>
    private readonly bool[] _wantsJack = new bool[MaxSlices];

    /// <summary>Slice i listens on the Rx2 jack (ADC1) rather than the main
    /// antenna. A slice on another slice's stream has no input of its own.</summary>
    internal bool WantsJack(int i) => i == 0 ? A1OnRx2Jack
        : HasRx2Jack && i > 0 && i < MaxSlices && !SharesStream(i) && _wantsJack[i];

    // ---- RX2 in the RX antenna menu: A1 on the Rx2 jack, per band ----
    private const string Rx2Port = "Rx2", Rx2Label = "RX2";

    /// <summary>The antenna band name ("20m", "Xvtr") a frequency is in.</summary>
    private static string? AntennaBandOf(long hz) =>
        SimpleHPSDR.Band.Find(hz) is { } band ? band.Transverter ? "Xvtr" : band.Name + "m" : null;

    private bool BandOnRx2Jack(string? band) =>
        HasRx2Jack && band is not null && _settings.RxOnRx2JackBands.Contains(band);

    /// <summary>A1's own band has the Rx2 jack as its RX antenna.</summary>
    private bool A1OnRx2Jack => BandOnRx2Jack(AntennaBandOf(RxHz(0)));

    /// <summary>The RX menu's RX2 entry, there only on a radio with the jack.</summary>
    private void SyncRx2Choice()
    {
        var have = RxAntennas.FirstOrDefault(c => Equals(c.Value, Rx2Port));
        if (HasRx2Jack && have is null && RxAntennas.Count > 0)
            RxAntennas.Add(new Choice(Rx2Label, Rx2Port, c => _ = SetAntennaAsync(rx: (string)c.Value)));
        else if (!HasRx2Jack && have is not null)
            RxAntennas.Remove(have);
    }

    private void SetBandOnRx2Jack(string band, bool on)
    {
        var bands = _settings.RxOnRx2JackBands;
        if (on == bands.Contains(band)) return;
        if (on) bands.Add(band); else bands.Remove(band);
        _settings.Save();
    }

    /// <summary>Slice i's input button shows: the radio has the jack and the
    /// slice is on. A1 has no button; it is always the main antenna. Nor has
    /// a slice on another slice's stream: it hears that slice's input.</summary>
    public bool ShowSliceInput(int i) => HasRx2Jack && SliceOn(i) && i > 0 && !SharesStream(i);
    public string SliceInputLabel(int i) => WantsJack(i) ? "Rx2 jack" : "Main";

    /// <summary>The desktop view's B1 button.</summary>
    public bool ShowB1Input => ShowSliceInput(PanPrimary(1));
    public string B1InputLabel => SliceInputLabel(PanPrimary(1));
    private bool _sendingSliceInput;

    private async Task LoadRx2JackAsync()
    {
        bool has = false;
        if (_radio is { Protocol2: true })
            try { has = (await _client!.GetCapabilitiesAsync()).RxAdcCount > 1; }
            catch (Exception) { }
        HasRx2Jack = has;
        // B1 is RX2's slice: its wanted input is the saved choice.
        _wantsJack[PanPrimary(1)] = _settings.SliceBOnRx2Jack;
        NotifyAntennaText();
        SyncSliceInputs();
    }

    /// <summary>The slice layout changed: B1 takes the saved choice, and the
    /// other slices start on the main input.</summary>
    private void LayoutChangedForJack()
    {
        Array.Clear(_wantsJack);
        _wantsJack[PanPrimary(1)] = _settings.SliceBOnRx2Jack;
        NotifyAntennaText();
    }

    /// <summary>Flip a slice's input between the main antenna and the Rx2 jack.</summary>
    public void ToggleSliceInput(int i)
    {
        if (i <= 0 || i >= MaxSlices || SharesStream(i)) return;
        _wantsJack[i] = !_wantsJack[i];
        if (i == PanPrimary(1))
        {
            _settings.SliceBOnRx2Jack = _wantsJack[i];
            _settings.Save();
        }
        if (SliceOn(i)) _ = SendSliceInputAsync(i, WantsJack(i) ? (byte)1 : (byte)0);
        CheckAttSource();
        NotifyAntennaText();
    }

    // ---- ATT follows the active slice's input ----
    // While the active slice listens on the Rx2 jack, the ATT and Pre controls
    // set the second ADC's attenuator; otherwise the main input's, as before.
    // The engine's auto ATT already protects each ADC.

    /// <summary>ATT is acting on the Rx2 jack (ADC1). A slice on another
    /// slice's stream follows that slice's input.</summary>
    public bool AttOnRx2Jack => WantsJack(StreamOf(ActiveRx));
    private bool _attWasRx2;

    private void CheckAttSource()
    {
        // Nothing can be read before IsConnected: connecting checks again after it.
        if (!IsConnected) return;
        bool rx2 = AttOnRx2Jack;
        if (rx2 == _attWasRx2) return;
        _attWasRx2 = rx2;
        NotifyLna();
        _ = rx2 ? ShowRx2JackAttAsync(baseline: true) : ShowMainAttAsync();
    }

    /// <summary>Show ADC1's attenuation, auto-ATT offset and overload. The
    /// baseline only when switching to it, so a poll can't undo a click.</summary>
    private async Task ShowRx2JackAttAsync(bool baseline = false)
    {
        if (!IsConnected) return;
        AdcProtectionStatusDto p;
        try { p = await _client!.GetAdcStatusAsync(); }
        catch (Exception) { return; }
        if (!AttOnRx2Jack || p.PhysicalAdcs?.FirstOrDefault(a => a.PhysicalAdcSource == 1) is not { } adc) return;
        _applyingState = true;
        try
        {
            if (baseline) AttenDb = adc.BaselineDb;
            AttOffsetDb = adc.OffsetDb;
            AdcOverload = adc.Warning;
        }
        finally { _applyingState = false; }
        NotifyAttText();
    }

    private async Task ShowMainAttAsync()
    {
        if (!IsConnected) return;
        StateDto s;
        try { s = await _client!.GetStateAsync(); }
        catch (Exception) { return; }
        if (AttOnRx2Jack) return;
        _applyingState = true;
        try
        {
            AttenDb = s.AttenDb;
            AttOffsetDb = s.AttOffsetDb;
            AdcOverload = s.AdcOverloadWarning;
        }
        finally { _applyingState = false; }
        NotifyAttText();
    }

    private void NotifyAttText()
    {
        OnPropertyChanged(nameof(AttenText));
        OnPropertyChanged(nameof(PreLabel));
        OnPropertyChanged(nameof(RfText));
    }

    /// <summary>Give each on-slice the input it wants when the engine has a
    /// different one.</summary>
    private void SyncSliceInputs()
    {
        if (!IsConnected || !HasRx2Jack || _sendingSliceInput) return;
        for (int i = 0; i < MaxSlices; i++)
        {
            if (!SliceOn(i) || SharesStream(i) || _slices[i] is not { } r) continue;
            byte want = WantsJack(i) ? (byte)1 : (byte)0;
            if (r.AdcSource == want) continue;
            // The slice state is a second old at worst: don't repeat a send it hasn't caught up with
            // (this runs on every tuning step).
            if (_inputSent[i] == want && System.Diagnostics.Stopwatch.GetElapsedTime(_inputSentTicks[i]).TotalSeconds < 2) continue;
            _ = SendSliceInputAsync(i, want);
        }
    }

    private readonly byte?[] _inputSent = new byte?[MaxSlices];
    private readonly long[] _inputSentTicks = new long[MaxSlices];

    private async Task SendSliceInputAsync(int rx, byte adc)
    {
        _inputSent[rx] = adc;
        _inputSentTicks[rx] = System.Diagnostics.Stopwatch.GetTimestamp();
        _sendingSliceInput = true;
        try { await Try(() => _client!.SetReceiverAsync(rx, new ReceiverSetRequest(AdcSource: adc))); }
        finally { _sendingSliceInput = false; }
    }

    private static readonly string[] AntennaPorts = ["Ant1", "Ant2", "Ant3"];
    private readonly Dictionary<string, AntennaBandDto> _antennas = [];
    private string? _antennaBand;

    public ObservableCollection<Choice> TxAntennas { get; } = [];
    public ObservableCollection<Choice> RxAntennas { get; } = [];
    /// <summary>ANT1 to ANT3 only, for the Diversity window's main input (the Rx2 jack is its other input).</summary>
    public ObservableCollection<Choice> RxRelayAntennas { get; } = [];
    [ObservableProperty] private string _txAntLabel = "—";
    [ObservableProperty] private string _rxAntLabel = "—";
    [ObservableProperty] private bool _antennaBoxesEnabled;
    [ObservableProperty] private bool _hasTxRelays;
    [ObservableProperty] private bool _hasRxRelays;

    private static string PortLabel(string port) => port.ToUpperInvariant();

    private async Task LoadAntennasAsync()
    {
        try
        {
            var a = await _client!.GetAntennasAsync();
            HasTxRelays = a.HasTxAntennaRelays;
            HasRxRelays = a.HasRxAntennaRelays;
            _antennas.Clear();
            foreach (var b in a.Bands) _antennas[b.Band] = b;
        }
        catch (Exception) { }
        if (TxAntennas.Count == 0)
            foreach (var p in AntennaPorts)
            {
                TxAntennas.Add(new Choice(PortLabel(p), p, c => _ = SetAntennaAsync(tx: (string)c.Value)));
                RxAntennas.Add(new Choice(PortLabel(p), p, c => _ = SetAntennaAsync(rx: (string)c.Value)));
                RxRelayAntennas.Add(new Choice(PortLabel(p), p, c => _ = SetAntennaAsync(rx: (string)c.Value, relayOnly: true)));
            }
        SyncRx2Choice();
        ShowAntennasForBand();
        await LoadRx2JackAsync();
        await LoadLnaAsync();
    }

    /// <summary>Show the routing for the band the VFO is in.</summary>
    private void ShowAntennasForBand()
    {
        // Transverter bands share the engine's one Xvtr antenna route.
        _antennaBand = AntennaBandOf(VfoHz);
        // A band change can move A1 between the main antenna and the Rx2 jack.
        SyncSliceInputs();
        CheckAttSource();
        if (_antennaBand is null || !_antennas.TryGetValue(_antennaBand, out var a))
        {
            (TxAntLabel, RxAntLabel, AntennaBoxesEnabled) = ("—", "—", false);
            return;
        }
        AntennaBoxesEnabled = IsConnected || _antennas.Count > 0;
        bool jack = BandOnRx2Jack(_antennaBand);
        TxAntLabel = PortLabel(a.TxAnt);
        RxAntLabel = jack ? Rx2Label : PortLabel(a.RxAnt);
        Mark(TxAntennas, a.TxAnt);
        Mark(RxAntennas, jack ? Rx2Port : a.RxAnt);
        Mark(RxRelayAntennas, a.RxAnt);
        NotifyAntennaText();
    }

    /// <summary>Set this band's TX or RX antenna. RX2 is the Rx2 jack: the band's relay
    /// choice stays as it was (the other slices still use it), and A1 moves to the second
    /// input while it is on this band. relayOnly (the Diversity window) sets the relay
    /// without taking the band off the Rx2 jack.</summary>
    private async Task SetAntennaAsync(string? tx = null, string? rx = null, bool relayOnly = false)
    {
        if (!IsConnected || _antennaBand is not { } band || !_antennas.TryGetValue(band, out var a)) return;
        if (rx == Rx2Port)
        {
            SetBandOnRx2Jack(band, true);
            ShowAntennasForBand();
            return;
        }
        if (rx is not null && !relayOnly) SetBandOnRx2Jack(band, false);
        var req = new AntennaSetRequest(band, tx ?? a.TxAnt, rx ?? a.RxAnt, a.RxAux);
        await Try(async () =>
        {
            await _client!.SetAntennaAsync(req);
            _antennas[band] = new AntennaBandDto(band, req.TxAnt, req.RxAnt, req.RxAux);
            ShowAntennasForBand();
        });
    }
}

public sealed partial class MainViewModel
{
    /// <summary>A fresh antenna analyser, on the band and antenna in use.</summary>
    /// <summary>A wideband view of the connected radio.</summary>
    public WidebandViewModel NewWideband() => new(() => IsConnected ? _client : null, () => VfoHz);

    public SignalAnalyzerViewModel NewSignalAnalyzer() => new(() => IsConnected ? _client : null, SignalTargetNow);

    /// <summary>What the signal analyser looks at: the transmitting slice while keyed (with its
    /// TX filter's high cut), otherwise the active slice (with its RX filter's outer edge).</summary>
    private SignalTarget SignalTargetNow()
    {
        int rxHigh = Math.Max(Math.Abs(FilterLowHz), Math.Abs(FilterHighHz));
        if (!IsTransmitting)
            return new(false, VfoHz, Mode, rxHigh, SliceLabel(ActiveRx), false, double.NaN, double.NaN);
        var (hz, mode) = TxSlice();
        if (XitOn) hz += XitHz;
        int high = Math.Abs(_cutsSent?.High ?? ProfileCuts()?.High ?? rxHigh);
        return new(true, hz, mode, high, SliceLabel(TxRx), TunOn || TwoToneOn, MicLevelDbfs, AlcReductionDb(_latestTx));
    }

    public AnalyzerViewModel NewAnalyzer() =>
        new(() => IsConnected ? _client : null, VfoHz, TxAntLabel is "—" or "" ? "ANT1" : TxAntLabel);
}
