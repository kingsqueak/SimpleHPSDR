using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Net;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleHPSDR.Engine;
using SimpleHPSDR.Contracts;

namespace SimpleHPSDR.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private static readonly RxMode[] ModeOrder =
        [RxMode.LSB, RxMode.USB, RxMode.CWL, RxMode.CWU, RxMode.AM, RxMode.SAM, RxMode.FM, RxMode.DIGL, RxMode.DIGU];
    private static readonly int[] Steps = [1, 5, 10, 100, 500, 1_000, 5_000, 10_000, 100_000];

    private readonly Settings _settings = Settings.Load();

    /// <summary>The app's settings, for the window code (layout choice).</summary>
    public Settings AppSettings => _settings;
    private readonly EngineHost _engine = new();
    private StationClient? _client;
    private RadioChoice? _radio;
    // One per receiver: a frequency still waiting after a quick switch of
    // receiver goes to the receiver it was tuned on, and isn't replaced by
    // the other receiver's.
    private readonly Latest<long>[] _vfoSenders;
    private readonly Latest<double> _afSender;
    private readonly Latest<int> _attSender, _att1Sender;
    private bool _applyingState;
    private readonly ConcurrentQueue<DisplayFrame> _frames = new();
    private int _framesScheduled;
    private float _latestDbm = -140;
    private int _meterScheduled;
    private readonly DispatcherTimer _statePoll = new() { Interval = TimeSpan.FromSeconds(1) };

    [ObservableProperty] private string _status = "Starting engine…";
    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private string _radioLabel = "No radio";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(FrequencyText))]
    private long _vfoHz;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(FilterText))] private int _filterLowHz;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(FilterText))] private int _filterHighHz;

    /// <summary>The receive filter's width, for the touch layout's Filter button.</summary>
    public string FilterText
    {
        get
        {
            int w = Math.Abs(FilterHighHz - FilterLowHz);
            return w == 0 ? "" : w >= 1000 ? $"{w / 1000.0:0.0#}k" : $"{w}";
        }
    }
    [ObservableProperty] private double _afGainDb;
    [ObservableProperty] private double _attenDb;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(PreLabel))] [NotifyPropertyChangedFor(nameof(RfText))]
    private bool _preampOn;
    [ObservableProperty] private bool _autoAtt;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(AttenText))] [NotifyPropertyChangedFor(nameof(RfText))]
    private int _attOffsetDb;
    [ObservableProperty] private bool _adcOverload;
    [ObservableProperty] private bool _muted;
    [ObservableProperty] private double _signalDbm = -140;
    [ObservableProperty] private string _sUnits = "S0";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(PeakSUnits))]
    private double _peakDbm = -140;
    public string PeakSUnits => ToSUnits(PeakDbm);
    private DateTime _peakAt;
    private static readonly TimeSpan PeakHold = TimeSpan.FromSeconds(3);
    [ObservableProperty] private string _frequencyEntry = "";
    /// <summary>True while the frequency display is replaced by its entry box.</summary>
    [ObservableProperty] private bool _editingFrequency;

    public ObservableCollection<Choice> Bands { get; } = [];
    public ObservableCollection<Choice> Modes { get; } = [];
    /// <summary>The five filter buttons: engine slots F1-F5 for the current mode.</summary>
    public ObservableCollection<FilterSlot> Filters { get; } = [];
    private static readonly string[] FilterSlotNames = ["F1", "F2", "F3", "F4", "F5"];
    public ObservableCollection<Choice> TuneSteps { get; } = [];
    // Span = receiver sample rate. 768k and 1.5M are Protocol 2 only.
    private static readonly int[] SpanRatesP1 = [48_000, 96_000, 192_000, 384_000];
    private static readonly int[] SpanRatesP2 = [48_000, 96_000, 192_000, 384_000, 768_000, 1_536_000];
    // A USB receiver's own rates: below 192k the engine would give 192k anyway.
    private static readonly int[] SpanRatesUsb = [192_000, 384_000, 768_000, 1_536_000];
    public ObservableCollection<Choice> SpanRates { get; } = [];
    [ObservableProperty] private string _spanLabel = "";

    private static string RateLabel(int hz) => hz >= 1_000_000 ? $"{hz / 1e6:0.#}M" : $"{hz / 1000}k";

    private void LoadSpanRates(RadioKind kind, int current)
    {
        SpanRates.Clear();
        foreach (var r in kind switch { RadioKind.P2 => SpanRatesP2, RadioKind.Usb => SpanRatesUsb, _ => SpanRatesP1 })
            SpanRates.Add(new Choice(RateLabel(r), r, c => _ = SelectSpanAsync((int)c.Value)));
        Mark(SpanRates, current);
        _sampleRateHz = current;
        NotifyZoomSpan();
        SpanLabel = RateLabel(current);
    }

    private async Task SelectSpanAsync(int hz)
    {
        if (!IsConnected) return;
        await Try(async () =>
        {
            await _client!.SetSampleRateAsync(hz);
            Mark(SpanRates, hz);
            _sampleRateHz = hz;
            NotifyZoomSpan();
            SpanLabel = RateLabel(hz);
            // Reconnects use this rate, so remember it.
            _settings.SampleRate = hz;
            _settings.Save();
        });
    }

    // Waterfall resolution (engine display FFT size) and speed (a row every N
    // display frames at 30 frames/s). Both live in the engine's display settings.
    private static readonly int[] FftSizes = [4096, 8192, 16_384, 32_768, 65_536, 131_072];
    private static readonly int[] WaterfallPeriods = [1, 2, 3, 5, 10];
    private const int DefaultFftSize = 16_384;
    public ObservableCollection<Choice> Resolutions { get; } = [];
    public ObservableCollection<Choice> WaterfallSpeeds { get; } = [];
    [ObservableProperty] private string _resolutionLabel = "";
    [ObservableProperty] private string _speedLabel = "";

    private static string SpeedText(int period) => $"{30 / period}/s";

    private async Task LoadDisplayTuningAsync()
    {
        int fft = DefaultFftSize, period = 1;
        try
        {
            var t = await _client!.GetDisplayTuningAsync();
            fft = t.RxDisplayFftSize ?? DefaultFftSize;
            period = t.WaterfallUpdatePeriod;
        }
        catch (Exception) { }
        _displayFftSize = fft;
        Resolutions.Clear();
        foreach (var n in FftSizes)
            Resolutions.Add(new Choice($"{n / 1024}k", n, c => _ = SelectResolutionAsync((int)c.Value)));
        WaterfallSpeeds.Clear();
        foreach (var p in WaterfallPeriods)
            WaterfallSpeeds.Add(new Choice(SpeedText(p), p, c => _ = SelectSpeedAsync((int)c.Value)));
        Mark(Resolutions, fft);
        Mark(WaterfallSpeeds, period);
        ResolutionLabel = $"{fft / 1024}k";
        SpeedLabel = SpeedText(period);
    }

    private int _displayFftSize = DefaultFftSize;

    private async Task SelectResolutionAsync(int fft) => await Try(async () =>
    {
        await _client!.SetDisplayTuningAsync(fftSize: fft);
        _displayFftSize = fft;
        Mark(Resolutions, fft);
        ResolutionLabel = $"{fft / 1024}k";
    });

    private async Task SelectSpeedAsync(int period) => await Try(async () =>
    {
        await _client!.SetDisplayTuningAsync(waterfallPeriod: period);
        Mark(WaterfallSpeeds, period);
        SpeedLabel = SpeedText(period);
    });

    // Panadapter zoom. The engine zooms by whole levels (span = sample rate /
    // level); the slider is smooth: the engine gets the whole level at or below
    // the chosen zoom and the display stretches the rest (the views' TargetSpanHz).
    // Each panadapter has its own zoom and Centre: the Zoom button and its
    // two sliders act on the pan the active slice sits on (ZoomRx).
    // ZoomLevel is pan A's engine level (the flat endpoint), _zoomLevelB pan B's
    // (receiver B1's).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZoomLabel))] [NotifyPropertyChangedFor(nameof(ZoomOn))]
    [NotifyPropertyChangedFor(nameof(ZoomSpanText))] [NotifyPropertyChangedFor(nameof(ZoomSlider))]
    private int _zoomLevel = 1;
    private int _zoomLevelB = 1;
    private readonly double[] _zoomFine = [1, 1];   // each pan's chosen zoom, 1 = full span
    /// <summary>The pan the Zoom button and its sliders act on: the active
    /// slice's. RX2's pan exists only while B1 is on.</summary>
    private int ZoomRx => ActivePan;
    private int EngineZoom(int rx) => Math.Max(1, rx == 0 ? ZoomLevel : _zoomLevelB);
    private double LastZoomedFine(int rx) => rx == 0 ? _settings.ZoomOnFine : _settings.ZoomOnFineB;
    public string ZoomLabel => ZoomOn ? ZoomSpanText : "full";
    public bool ZoomOn => _zoomFine[ZoomRx] > 1.001;
    public string ZoomSpanText => SpanText(ZoomOn ? _zoomFine[ZoomRx] : Math.Max(LastZoomedFine(ZoomRx), 1));
    private string SpanText(double zoom)
    {
        if (_sampleRateHz <= 0) return $"{zoom:0.#}×";
        double hz = _sampleRateHz / zoom;
        return hz >= 1000 ? $"{hz / 1000:0} kHz" : $"{hz:0} Hz";
    }
    /// <summary>For a panadapter (0 = RX1's, 1 = RX2's): the span to show, 0 when it is what the engine sends.</summary>
    public double ZoomTargetSpanFor(int pan)
    {
        double fine = _zoomFine[Math.Clamp(pan, 0, 1)];
        return _sampleRateHz > 0 && fine > 1.001 ? _sampleRateHz / fine : 0;
    }

    private void NotifyZoomControls()
    {
        OnPropertyChanged(nameof(ZoomSlider));
        OnPropertyChanged(nameof(ZoomOn));
        OnPropertyChanged(nameof(ZoomLabel));
        OnPropertyChanged(nameof(ZoomSpanText));
    }

    private const double MaxZoom = 32;
    /// <summary>The span slider, logarithmic: 0 = full span, 5 = 1/32 of it.</summary>
    public double ZoomSliderMax => Math.Log2(MaxZoom);
    public double ZoomSlider
    {
        get => Math.Log2(_zoomFine[ZoomRx]);
        set => SetZoomFine(ZoomRx, Math.Pow(2, Math.Clamp(value, 0, ZoomSliderMax)));
    }

    // RX2's Centre is done in the display: the engine keeps RX2's dial in the
    // middle of what it sends (it can only offset RX1's), so RX2 asks the engine
    // for a wider picture than the chosen span and shows the part of it that
    // puts the dial where Centre says. This is how much wider: 1 = dial centred.
    private const double MaxZoomNeed = 1.9;   // Center at its limit, 90%
    private double ZoomNeed(int rx) => rx == 1 ? 1 + Math.Abs(EffectiveDialPositionOf(1)) / 100.0 : 1;
    private int BestEngineZoom(int rx, double zoom) =>
        Math.Clamp((int)Math.Floor(zoom / ZoomNeed(rx) + 1e-9), 1, (int)MaxZoom);

    private void SetZoomFine(int rx, double zoom, bool persist = true)
    {
        if (!IsConnected) return;
        zoom = Math.Clamp(zoom, 1, MaxZoom);
        if (Math.Abs(zoom - _zoomFine[rx]) < 1e-6) return;
        _zoomFine[rx] = zoom;
        if (zoom > 1.001 && persist)
        {
            if (rx == 0) _settings.ZoomOnFine = zoom; else _settings.ZoomOnFineB = zoom;
            _settings.Save();
        }
        NotifyZoomControls();
        // Each new engine zoom level costs a pause in the display frames (about
        // 130 ms: WDSP's analyzer restarts its input when the zoom changes), so
        // while the zoom is moving ask for as few as possible. The display
        // stretches the current level up to 4x; zooming out past it needs wider
        // frames, so drop well below the target at once (room to keep going);
        // the best level for where it ends is set once it settles.
        double wanted = zoom / ZoomNeed(rx);
        int current = EngineZoom(rx);
        if (wanted < current - 1e-9)
            SetZoom(rx, Math.Max(1, (int)Math.Floor(wanted / 2)));
        else if (zoom / current > MaxStretch)
            SetZoom(rx, BestEngineZoom(rx, zoom));
        SettleZoomSoon(rx);
    }

    private void SettleZoomSoon(int rx, int afterMs = 300)
    {
        var timer = _zoomSettle[rx] ??= new Avalonia.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(afterMs),
            Avalonia.Threading.DispatcherPriority.Background, (_, _) => { _zoomSettle[rx]!.Stop(); SettleZoom(rx); });
        timer.Stop();
        timer.Interval = TimeSpan.FromMilliseconds(afterMs);
        timer.Start();
    }

    private const double MaxStretch = 3.5;   // under SpectrumView's 4x limit
    private readonly Avalonia.Threading.DispatcherTimer?[] _zoomSettle = new Avalonia.Threading.DispatcherTimer?[2];

    private void SettleZoom(int rx)
    {
        if (!IsConnected || (rx == 1 && !ShowPanadapterB)) return;
        int best = BestEngineZoom(rx, _zoomFine[rx]);
        if (best != EngineZoom(rx)) SetZoom(rx, best);
    }

    // A zoom change from the engine (band recall, the 1 s poll) that the chosen
    // zoom doesn't account for: follow it.
    partial void OnZoomLevelChanged(int value)
    {
        if (_settingZoom || _zoomSender is { Busy: true }) return;
        FollowEngineZoom(0, value);
    }

    private void FollowEngineZoom(int rx, int level)
    {
        // A level the display can stretch to the chosen zoom is fine as it is
        // (the app keeps the engine below it while zooming).
        if (level <= _zoomFine[rx] + 1e-9 && _zoomFine[rx] / level <= 4) return;
        _zoomFine[rx] = level;
        NotifyZoomControls();
    }

    /// <summary>RX2's engine zoom level, from the state poll.</summary>
    private void FollowEngineZoomB(int level)
    {
        if (level == _zoomLevelB || _zoomSenderB is { Busy: true }) return;
        _zoomLevelB = level;
        FollowEngineZoom(1, level);
        // An off-centre dial needs a wider picture than the engine may be sending.
        if (BestEngineZoom(1, _zoomFine[1]) != level) SettleZoomSoon(1);
    }

    /// <summary>Where the dial sits across the panadapter: -90 (left) to +90 (right)
    /// percent of half the span, 0 = centre. Works with CTUN on or off. The
    /// slider shows the receiver with the controls; each has its own.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DialPositionText))]
    private double _dialPosition;
    public string DialPositionText => Math.Abs(DialPosition) < 0.5 ? "center"
        : DialPosition < 0 ? $"left {-DialPosition:0}%" : $"right {DialPosition:0}%";
    private Latest<double>? _dialSender;
    private bool _showingDial;

    private double DialPositionOf(int rx) =>
        Math.Clamp(rx == 0 ? _settings.DialPosition : _settings.DialPositionB, -90, 90);

    /// <summary>The dial placement that actually applies: the Centre slider's
    /// value with CTUN on (room to roam inside the frozen window), centred
    /// with CTUN off, where an off-centre dial would only push the tuned
    /// signal off to one side.</summary>
    private double EffectiveDialPositionOf(int rx) => CtunOn ? DialPositionOf(rx) : 0;

    /// <summary>For RX2's panadapter: where its dial goes across the display,
    /// 0 (left) to 1 (right). RX1's is placed by the engine.</summary>
    public double Rx2DialAt => (1 + EffectiveDialPositionOf(1) / 100.0) / 2;

    /// <summary>The Zoom button and sliders now show another receiver's values.</summary>
    private void ShowZoomControlsForActive()
    {
        _showingDial = true;
        DialPosition = DialPositionOf(ZoomRx);
        _showingDial = false;
        NotifyZoomControls();
    }

    partial void OnDialPositionChanged(double value)
    {
        if (_applyingState || _showingDial) return;
        if (ZoomRx == 0)
        {
            _settings.DialPosition = value;
            _settings.Save();
            SendDialPosition();
            return;
        }
        _settings.DialPositionB = value;
        _settings.Save();
        // Off centre needs a wider picture from the engine, and each change of
        // its zoom level pauses the display for a moment. So on the first move
        // go straight to the level that covers the slider's whole travel (the
        // dial then follows the slider at once), and pick the best level for
        // where it ends only once it has rested a good while: a pause in the
        // middle of a drag must not change the level back and forth.
        int roomy = Math.Clamp((int)Math.Floor(_zoomFine[1] / MaxZoomNeed + 1e-9), 1, (int)MaxZoom);
        if (EngineZoom(1) > roomy) SetZoom(1, roomy);
        SettleZoomSoon(1, afterMs: 2500);
    }

    [RelayCommand]
    private void CentreDial() => DialPosition = 0;

    private void SendDialPosition()
    {
        if (!IsConnected) return;
        (_dialSender ??= new Latest<double>(p => Try(() => _client!.SetDialPositionAsync(p / 100.0)))).Send(EffectiveDialPositionOf(0));
    }
    private Latest<int>? _zoomSender, _zoomSenderB;

    [ObservableProperty] private bool _ctunOn;

    // Panadapter trace range, kept at least 10 dB apart. With Auto on it
    // follows the noise floor; moving either slider turns Auto off.
    [ObservableProperty] private double _specMinDb;
    [ObservableProperty] private double _specMaxDb;
    [ObservableProperty] private bool _autoSpectrum;
    [ObservableProperty] private double _panFraction;

    /// <summary>The split where the Spec range fills the spectrum (see SpectrumView.ScaleFraction).</summary>
    public double SpecScaleFraction => _settings.SpecScaleFraction ?? _settings.PanFraction;

    partial void OnPanFractionChanged(double value)
    {
        _settings.PanFraction = value;
        _settings.Save();
    }
    private bool _applyingAutoRange;
    private const double AutoRangeDb = 50;
    private DateTime _lastAutoRange;

    partial void OnSpecMinDbChanged(double value)
    {
        if (value > SpecMaxDb - 10) SpecMaxDb = value + 10;
        SpecRangeEdited();
    }

    partial void OnSpecMaxDbChanged(double value)
    {
        if (value < SpecMinDb + 10) SpecMinDb = value - 10;
        SpecRangeEdited();
    }

    private void SpecRangeEdited()
    {
        if (_applyingAutoRange) return;
        AutoSpectrum = false;
        _settings.SpecMinDb = SpecMinDb;
        _settings.SpecMaxDb = SpecMaxDb;
        _settings.Save();
    }

    partial void OnAutoSpectrumChanged(bool value)
    {
        _settings.AutoSpectrum = value;
        _settings.Save();
        OnPropertyChanged(nameof(TraceFloorLiftDb));
    }

    // With Auto on, the noise floor sits at the bottom of the trace. This
    // lifts it: the trace (only the trace, not the waterfall's colours) shows
    // this many more dB under the floor. Display popup; saved, app only.
    public const double MaxAutoFloorLiftDb = 40;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(AutoFloorLiftText), nameof(TraceFloorLiftDb))]
    private double _autoFloorLiftDb;
    public string AutoFloorLiftText => $"{AutoFloorLiftDb:0} dB";
    /// <summary>What the panadapters use: the lift while Auto is on, none otherwise
    /// (by hand, Spec Min does the same job).</summary>
    public double TraceFloorLiftDb => AutoSpectrum ? AutoFloorLiftDb : 0;

    partial void OnAutoFloorLiftDbChanged(double value)
    {
        _settings.AutoFloorLiftDb = value;
        _settings.Save();
    }

    [RelayCommand]
    private void ToggleAutoSpectrum() => AutoSpectrum = !AutoSpectrum;

    /// <summary>POP on the waterfall: remembered between runs.</summary>
    public bool WaterfallPop
    {
        get => _settings.WaterfallPop;
        set
        {
            if (_settings.WaterfallPop == value) return;
            _settings.WaterfallPop = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    [RelayCommand]
    private void ToggleWaterfallPop() => WaterfallPop = !WaterfallPop;

    /// <summary>With Auto on, put the noise floor at the bottom with 50 dB above
    /// it (bright waterfall, tall trace); a few times a second so the sliders
    /// don't jitter.</summary>
    public void FollowNoiseFloor(double floorDb)
    {
        if (!AutoSpectrum || DateTime.UtcNow - _lastAutoRange < TimeSpan.FromMilliseconds(400)) return;
        _lastAutoRange = DateTime.UtcNow;
        _applyingAutoRange = true;
        // Inside the Display sliders' ranges, or opening that popup would clamp
        // the value, count it as an edit and turn Auto off.
        SpecMinDb = Math.Clamp(Math.Round(floorDb), -160, -40);
        SpecMaxDb = Math.Clamp(Math.Round(floorDb + AutoRangeDb), -130, 0);
        _applyingAutoRange = false;
    }

    private DateTime _lastAutoRangeB;
    private (double Min, double Max) _rangeB = (-130, -80);

    /// <summary>Pan B's range: with Auto it follows its own noise
    /// floor (another band can sit far lower or higher), otherwise the sliders.</summary>
    public (double Min, double Max) SliceBRange(double floorDb)
    {
        if (!AutoSpectrum) return (SpecMinDb, SpecMaxDb);
        if (DateTime.UtcNow - _lastAutoRangeB >= TimeSpan.FromMilliseconds(400))
        {
            _lastAutoRangeB = DateTime.UtcNow;
            _rangeB = (Math.Round(floorDb), Math.Round(floorDb + AutoRangeDb));
        }
        return _rangeB;
    }
    public ObservableCollection<Choice> NoiseBlankers { get; } = [];
    public ObservableCollection<Choice> NoiseReductions { get; } = [];

    public RxMode Mode { get; private set; } = RxMode.USB;
    public int StepHz => _settings.TuneStepHz;
    public string StepLabel => StepHz >= 1000 ? $"{StepHz / 1000}k" : $"{StepHz}";
    // The frequency in three pieces, so the digit the step moves can be yellow.
    private int StepDigitIndex
    {
        get
        {
            int fromRight = _hoverDigitPlace >= 0 ? _hoverDigitPlace : (int)Math.Floor(Math.Log10(StepHz));
            var text = FrequencyText;
            for (int i = text.Length - 1; i >= 0; i--)
                if (char.IsDigit(text[i]) && fromRight-- == 0) return i;
            return -1;
        }
    }
    // The digit under the pointer, as a power of ten (0 = Hz), or -1. It takes
    // the highlight while the pointer is there, and the wheel tunes that place.
    private int _hoverDigitPlace = -1;
    public int HoverDigitPlace
    {
        get => _hoverDigitPlace;
        set
        {
            if (_hoverDigitPlace == value) return;
            _hoverDigitPlace = value;
            NotifyFrequencyDigits();
        }
    }

    public string FrequencyHead => StepDigitIndex < 0 ? FrequencyText : FrequencyText[..StepDigitIndex];
    public string FrequencyDigit => StepDigitIndex < 0 ? "" : FrequencyText[StepDigitIndex].ToString();
    public string FrequencyTail => StepDigitIndex < 0 ? "" : FrequencyText[(StepDigitIndex + 1)..];

    partial void OnVfoHzChanged(long value)
    {
        NotifyFrequencyDigits();
        OnPropertyChanged(RxReadouts);
        RefreshSwlStation();
        LoadPsCorrectionForBand();
    }

    private void NotifyFrequencyDigits()
    {
        OnPropertyChanged(nameof(FrequencyHead));
        OnPropertyChanged(nameof(FrequencyDigit));
        OnPropertyChanged(nameof(FrequencyTail));
    }

    public string FrequencyText => VfoHz.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.');
    public string AfGainText => $"{AfGainDb:0} dB";
    // Thetis-style front-end steps: the G2 has one preamp switch, so the
    // other steps are step-attenuator presets.
    private static readonly int[] PreAttenSteps = [0, 10, 20, 30];

    /// <summary>Second line of the Pre button: "on", "0 dB", or the attenuation.</summary>
    public string PreLabel => PreampOn && !AttOnRx2Jack ? "on" : AttenDb < 0.5 ? "0 dB" : $"−{AttenDb:0}";

    /// <summary>preamp on → 0 dB → −10 → −20 → −30 → preamp on. From an
    /// in-between attenuation, go to the next step down.</summary>
    [RelayCommand]
    private void CyclePre()
    {
        if (!IsConnected) return;
        if (PreampOn && !AttOnRx2Jack)
        {
            PreampOn = false;
            AttenDb = 0;
            return;
        }
        int att = (int)Math.Round(AttenDb);
        int next = PreAttenSteps.FirstOrDefault(s => s > att, -1);
        if (next < 0 && AttOnRx2Jack)
        {
            AttenDb = 0;   // the preamp is the main input's; the Rx2 jack cycles 0 to 30 dB
        }
        else if (next < 0)
        {
            AttenDb = 0;
            PreampOn = true;
        }
        else
        {
            AttenDb = next;
        }
    }

    public string AttenText => (AttOffsetDb > 0 ? $"{AttenDb:0}+{AttOffsetDb} dB" : $"{AttenDb:0} dB")
        + (AttOnRx2Jack ? " Rx2" : "");
    /// <summary>What the RF button shows.</summary>
    public string RfText => PreampOn && !AttOnRx2Jack ? "pre on" : AttenText;

    /// <summary>Set by the window: shows Config beside the main window, and
    /// completes when it closes. The radio stays usable meanwhile.</summary>
    public Func<SettingsViewModel, Task>? ShowSettings { get; set; }
    /// <summary>Set by the window: closes Config if it's open.</summary>
    public Action? CloseSettings { get; set; }
    private bool _settingsOpen;
    /// <summary>Set by the window: brings an open Config forward.</summary>
    public Action? FocusSettings { get; set; }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task OpenSettingsAsync()
    {
        if (_settingsOpen)
        {
            FocusSettings?.Invoke();
            return;
        }
        if (_client is null || ShowSettings is null) return;
        var settings = new SettingsViewModel(() => _client!)
        {
            MeasuredTxPeak = MeasuredTxPeak,
            MeasuredHwPeak = MeasuredHwPeak,
            AppSettings = _settings,
            HasRx2Jack = HasRx2Jack,
            RxJackBandsChanged = ShowAntennasForBand,
            RestartEngine = RestartEngineAsync,
            OpenPsSetup = () => _ = OpenPsSetupAsync(),
            FollowRxFilterNow = () => FollowRxFilterAsync(),
            RestartG2Panel = RestartG2PanelAsync,
            G2PanelStatusText = G2PanelStatus,
            G2PanelFound = G2PanelProduct,
            RestartDial = RestartDial,
            DialStatusText = DialStatus,
            RadioName = _radio is { } r && r.Label.EndsWith(" " + r.Ip) ? r.Label[..^(r.Ip.Length + 1)] : null,
        };
        settings.PaMaxPowerSaved += SetPowerScale;
        settings.AudioSaved += () => _ = LoadMicSourcesAsync();
        settings.TransvertersSaved += ShowTransverterBands;
        settings.BandStripChanged += () => _ = LoadBandStripAsync();
        settings.Studio.ViewingChanged += viewing => StudioMetering = viewing;
        _studioView = settings.Studio;
        settings.TxProfilesChanged += RefreshTxProfiles;
        _settingsView = settings;
        NoteStudioBypass();
        _ = settings.LoadAsync();
        _settingsOpen = true;
        try { await ShowSettings(settings); }
        finally
        {
            _settingsOpen = false;
            StudioMetering = false;   // the Studio window closes with Config
            _studioView = null;
            _settingsView = null;
            settings.TxProfilesChanged -= RefreshTxProfiles;
            RefreshTxProfiles();
        }
        if (IsConnected) await LoadAntennasAsync();
    }

    /// <summary>Set by the window: shows the radio picker and returns the choice.</summary>
    public Func<RadioPickerViewModel, Task<RadioChoice?>>? ShowRadioPicker { get; set; }
    public Func<DspPrepViewModel, Task>? ShowDspPrep { get; set; }
    public (double Width, double Height) MiniSize => (_settings.MiniWidth, _settings.MiniHeight);
    public (int X, int Y)? MiniPosition =>
        _settings.MiniX is int x && _settings.MiniY is int y ? (x, y) : null;

    public void RememberMiniWindow(double width, double height, int x, int y)
    {
        (_settings.MiniWidth, _settings.MiniHeight) = (width, height);
        (_settings.MiniX, _settings.MiniY) = (x, y);
        _settings.Save();
    }
    /// <summary>Plan names and the one preselected; the index chosen.</summary>
    public Func<IReadOnlyList<string>, int, Task<int>>? ShowFirstStart { get; set; }
    /// <summary>Radio, reason, log path; true to restart the engine.</summary>
    public Func<string, string, string, Task<bool>>? ShowEngineStopped { get; set; }
    public event Action<DisplayFrame>? Display;
    public event Action? DisplayReset;

    public MainViewModel()
    {
        SpectrumLook.Apply(_settings);
        LoadVoiceKeyer();
        RefreshTxProfiles();
        _vfoSenders = [.. Enumerable.Range(0, MaxSlices).Select(rx => new Latest<long>(hz => _client!.SetVfoAsync(hz, rx)))];
        // Main AF is the station-wide master; each slice has its own trim on top.
        _afSender = new Latest<double>(db => _client!.SetAfGainAsync(db));
        _attSender = new Latest<int>(db => _client!.SetAttenuatorAsync(db));
        _att1Sender = new Latest<int>(db => _client!.SetG2OptionsAsync(adc1AttenDb: db));

        foreach (var b in SimpleHPSDR.Band.All)
            Bands.Add(new Choice(b.Name, b, c => _ = SelectBandAsync((Band)c.Value)));
        foreach (var m in ModeOrder)
            Modes.Add(new Choice(m.ToString(), m, c => _ = SelectModeAsync((RxMode)c.Value)));
        Modes.Add(new Choice(SwlChoice, SwlChoice, c => _ = SelectSwlAsync()));
        if (DrmNative.Available) Modes.Add(new Choice(DrmChoice, DrmChoice, c => _ = SelectDrmAsync()));
        foreach (var s in Steps)
            TuneSteps.Add(new Choice(s >= 1000 ? $"{s / 1000}k" : $"{s}", s, c => SelectStep((int)c.Value)));
        foreach (var (label, mode) in new[]
                 { ("Off", Blanker.Off), ("NB1", Blanker.Nb1), ("NB2", Blanker.Nb2), ("SNB", Blanker.Snb) })
            NoiseBlankers.Add(new Choice(label, mode, c => _ = SelectNbAsync((Blanker)c.Value))
            {
                Params = mode == Blanker.Off ? null : NoisePanelFor(mode),
            });
        // Thetis numbering: NR1 LMS, NR2 Ephraim-Malah, NR3 RNNoise, NR4
        // libspecbleach; NNR is WDSP's neural reduction.
        foreach (var (label, mode) in new[]
                 {
                     ("Off", NrMode.Off), ("NR1", NrMode.Anr), ("NR2", NrMode.Emnr), ("NR3", NrMode.Rnnr),
                     ("NR4", NrMode.Sbnr), ("NNR", NrMode.Nnr),
                 })
            NoiseReductions.Add(new Choice(label, mode, c => _ = SelectNrAsync((NrMode)c.Value))
            {
                Params = mode == NrMode.Off ? null : NoisePanelFor(mode),
            });
        WireNoiseButtons();
        Mark(TuneSteps, _settings.TuneStepHz);
        LoadCwDecoderChoice();
        _specMinDb = _settings.SpecMinDb;
        _specMaxDb = _settings.SpecMaxDb;
        _autoSpectrum = _settings.AutoSpectrum;
        _autoFloorLiftDb = Math.Clamp(_settings.AutoFloorLiftDb, 0, MaxAutoFloorLiftDb);
        _panFraction = _settings.PanFraction;
        if (_settings.SpecScaleFraction is null)
        {
            _settings.SpecScaleFraction = _settings.PanFraction;
            _settings.Save();
        }
        _autoAgcOffsetDb = Math.Clamp(_settings.AutoAgcOffsetDb, 0, 40);
        // One time only: switch the close-up to high resolution with the colour fill
        // for everyone, including anyone who had turned either off. Changes the
        // operator makes after that are kept.
        if (!_settings.CloseUpDefaultsApplied)
        {
            _settings.CloseUpHighRes = true;
            _settings.CloseUpColoured = true;
            _settings.CloseUpDefaultsApplied = true;
            _settings.Save();
        }
        // One time only, on a Raspberry Pi: high resolution starts off there,
        // new install or not. It can be turned on again and then stays on.
        if (Settings.IsRaspberryPi && !_settings.CloseUpPiDefaultApplied)
        {
            _settings.CloseUpHighRes = false;
            _settings.CloseUpPiDefaultApplied = true;
            _settings.Save();
        }
        _closeUpColoured = _settings.CloseUpColoured;
        _closeUpHighRes = _settings.CloseUpHighRes;
        _closeUpDetail = Math.Clamp(_settings.CloseUpDetail, 0, 2);
        _closeUpAverageSec = Math.Clamp(_settings.CloseUpAverageSec, MinCloseUpAverageSec, MaxCloseUpAverageSec);
        _dialPosition = DialPositionOf(0);
    }

    // ---- startup and connection ---------------------------------------

    public async Task StartAsync()
    {
        StartClock();
        StartDial();
        _engine.ComputerAudio = !_settings.AudioToRadio;
        _engine.NativeG2 = _settings.G2Computer;
        _engine.Stopped += code => Dispatcher.UIThread.Post(() => _ = OnEngineStoppedAsync(code));
        try
        {
            await _engine.StartAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            Status = ex.Message;
            return;
        }

        StartCpuMonitor();
        _statePoll.Tick += async (_, _) => await PollStateAsync();
        CreateClient();
        await PrepareDspAsync();
        await ChooseBandPlanAsync();

        if (_settings is { AutoConnect: true, LastRadioIp: not null })
        {
            Status = "Looking for your radio…";
            RadioInfo[] found = [];
            try { found = await _client!.DiscoverAsync(); } catch (HttpRequestException) { }
            // A USB receiver has no MAC: its "usb:<serial>" address is what's remembered.
            var match = found.Select(r => new RadioEntry(r)).FirstOrDefault(r =>
                ((!r.Usb && r.Mac == _settings.LastRadioMac) || r.Info.IpAddress == _settings.LastRadioIp) && !r.Busy);
            if (match is not null && await ConnectAsync(match.ToChoice(RememberedAntenna(match))))
                return;
        }
        await ChooseRadioAsync();
    }

    /// <summary>First start: the user picks a band plan, which the engine then keeps.</summary>
    private async Task ChooseBandPlanAsync()
    {
        if (_settings.BandPlanDefaulted || ShowFirstStart is null) return;
        try
        {
            var regions = await _client!.GetBandRegionsAsync();
            int preselected = Math.Max(0, regions.FindIndex(r => r.Id == DefaultBandPlan));
            // The engine starts on Region 1 when nobody has chosen. Anything else
            // was chosen on purpose, so offer that.
            var current = await _client.GetBandRegionAsync();
            if (current != UnchosenBandPlan) preselected = Math.Max(preselected, regions.FindIndex(r => r.Id == current));
            int chosen = await ShowFirstStart([.. regions.Select(r => r.DisplayName), GeneralCoverageName], preselected);
            _settings.GeneralCoverage = chosen == regions.Count;
            // General Coverage still leaves the engine a plan for PA calibration.
            var id = regions[_settings.GeneralCoverage ? preselected : Math.Clamp(chosen, 0, regions.Count - 1)].Id;
            if (id != current) await _client.SetBandRegionAsync(id);
            _settings.BandPlanDefaulted = true;
            _settings.Save();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or StationException)
        {
            Status = $"Band plan not set: {ex.Message}";
        }
    }

    /// <summary>Show the engine's first-start preparation, if it's still going.</summary>
    private async Task PrepareDspAsync()
    {
        if (ShowDspPrep is null) return;
        var prep = new DspPrepViewModel(_client!);
        if (!await prep.NeededAsync()) return;
        Status = "Preparing DSP (first start only)…";
        await ShowDspPrep(prep);
    }

    /// <summary>A client for the running engine, with all stream handlers.</summary>
    private void CreateClient()
    {
        _client = new StationClient(_engine.BaseUri);
        _client.Display += QueueFrame;
        _client.SignalDbm += (rx, dbm) =>
        {
            if (rx != ActiveRx) return;
            _latestDbm = dbm;
            if (Interlocked.Exchange(ref _meterScheduled, 1) == 0)
                Dispatcher.UIThread.Post(() =>
                {
                    _meterScheduled = 0;
                    UpdateMeter(_latestDbm);
                });
        };
        WireTransmit(_client);
        WireMeters(_client);
        WirePureSignal(_client);
        WireMonitor(_client);
        WireAlerts(_client);
        _client.Vfo += v => Dispatcher.UIThread.Post(() =>
        {
            NoteStreamCentre(v.Receiver, v.RadioLoHz);
            if (v.Receiver == ActiveRx) { if (!_vfoSenders[ActiveRx].Busy) SetVfoLocal(v.VfoHz); }
            else if ((uint)v.Receiver < MaxSlices && _slices[v.Receiver] is { } r)
                _slices[v.Receiver] = r with { VfoHz = v.VfoHz };
            // The TX slice in split: PureSignal follows its band.
            if (v.Receiver != ActiveRx && v.Receiver == TxRx) LoadPsCorrectionForBand();
            CheckOutOfSpan();
        });
        _client.CwStatus += f => Dispatcher.UIThread.Post(() => OnCwStatus(f));
        _client.CwDecoded += f => Dispatcher.UIThread.Post(() => OnCwDecoded(f));
        _client.CwSettings += s => Dispatcher.UIThread.Post(() => ShowCwSettings(s));
        _client.StreamClosed += reason => Dispatcher.UIThread.Post(() => _ = OnStreamClosedAsync(reason));
    }

    /// <summary>Keep the engine's speaker output in step with the app's choice,
    /// and say so if this radio can't honour it, as nothing would be heard.
    /// True if that started an engine restart, which reconnects by itself.</summary>
    private async Task<bool> ApplyRadioSpeakerAsync(StationClient client)
    {
        try
        {
            if (_settings.AudioToRadio && !await client.GetRadioSpeakerAvailableAsync())
            {
                // Nothing would be heard, so go back to the computer.
                _settings.AudioToRadio = false;
                _settings.Save();
                await client.SetRadioSpeakerAsync(false);
                Dispatcher.UIThread.Post(() => _ = RestartEngineAsync());
                Status = "This radio has no speaker jack, so audio is back on the computer.";
                return true;
            }
            await client.SetRadioSpeakerAsync(_settings.AudioToRadio);
        }
        catch (Exception ex) { Status = $"Radio speaker: {ex.Message}"; }
        return false;
    }

    private bool _lostRadio;
    // Counts connections, so a late handler can tell a reconnect from the one it was for.
    private int _connection;

    // The stream carries the meters and the display. Without it nobody can see
    // what the radio is doing, and the engine only drops MOX for us, not TUNE
    // or 2-TONE, so unkey at once. If the engine itself died, its handler
    // takes over; give that a moment to show.
    private async Task OnStreamClosedAsync(string reason)
    {
        if (!IsConnected || _disposed != 0) return;
        _lostRadio = true;
        int connection = _connection;
        await UnkeyAsync();
        ClearKeyButtons();
        TrackFmDeviation();   // stops the DEV reads, now nothing is keyed
        Status = $"Lost the engine stream, so transmit was turned off: {reason}";
        await Task.Delay(2000);
        // A reconnect inside those 2 s is a new connection: leave it alone.
        if (!IsConnected || _engine.HasExited || connection != _connection) return;
        await DisconnectAsync();
        Status = "Lost the engine stream, so transmit was turned off. Choose a radio to reconnect.";
    }

    // Only asks while on a radio: otherwise (the firmware window included) a
    // restart must not reconnect by itself, and Choose radio restarts it anyway.
    private async Task OnEngineStoppedAsync(int exitCode)
    {
        if (_disposed != 0) return;
        Status = "The radio engine stopped.";
        if (!IsConnected && !_lostRadio) return;
        _lostRadio = false;
        var radio = _radio?.Label ?? RadioLabel;
        await DisconnectAsync();
        Status = "The radio engine stopped.";
        var reason = EngineHost.LastFatalLine() ?? $"It exited with code {exitCode}.";
        if (ShowEngineStopped is { } ask && await ask(radio, reason, EngineHost.LogPath))
            await RestartEngineAsync();
    }

    /// <summary>
    /// Restart the engine and reconnect to the same radio, so settings the
    /// engine only reads at startup (TCI and network CAT servers) take effect.
    /// Unkeys and disconnects cleanly first.
    /// </summary>
    public async Task RestartEngineAsync()
    {
        var radio = _radio;
        // A new engine starts from what it last saved, so carry these across.
        // Connecting makes slice A1 active, so it's A1's dial that's kept.
        // The control bank is A1's only while A1 is active (it's live, the
        // cached copy can be a poll behind); otherwise A1's cached state.
        bool a1 = ActiveRx == 0;
        long hz = a1 ? VfoHz : _slices[0]?.VfoHz ?? VfoHz;
        var (nb, anf) = a1
            ? (NoiseBlankers.FirstOrDefault(c => c.IsSelected)?.Value as Blanker?, AnfOn)
            : (_slices[0]?.Nr is { } n0 ? BlankerOf(n0) : null, _slices[0]?.Nr?.AnfEnabled ?? AnfOn);
        Status = "Restarting the engine…";
        if (!await StartEngineAgainAsync()) return;
        if (radio is null)
        {
            Status = "Engine restarted. Choose a radio.";
            return;
        }
        if (!await ConnectAsync(radio)) return;
        TuneTo(hz);
        await UpdateNrAsync(nr => (nb is { } b ? WithBlanker(nr, b) : nr) with { AnfEnabled = anf });
    }

    /// <summary>Stop the engine if it's running and start a new one. Whatever
    /// happens, Choose radio can try again.</summary>
    private async Task<bool> StartEngineAgainAsync()
    {
        await DisconnectAsync();
        _client?.Dispose();
        _client = null;
        _engine.Dispose();
        _engine.ComputerAudio = !_settings.AudioToRadio;
        _engine.NativeG2 = _settings.G2Computer;
        try
        {
            await _engine.StartAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            Status = $"Engine did not restart: {ex.Message}";
            return false;
        }
        CreateClient();
        return true;
    }

    [RelayCommand]
    private async Task ChooseRadioAsync()
    {
        // Config talks to the connection this is about to replace.
        CloseSettings?.Invoke();
        if (ShowRadioPicker is null) return;
        if ((_client is null || _engine.HasExited) && !await StartEngineAgainAsync()) return;
        if (_client is null) return;
        if (IsConnected) await DisconnectAsync();

        var picker = new RadioPickerViewModel(_client, _settings.AutoConnect, _settings.UsbAntennas);
        _ = picker.RefreshAsync();
        var choice = await ShowRadioPicker(picker);
        _settings.AutoConnect = picker.AutoConnect;
        _settings.Save();
        if (choice is null)
        {
            Status = "Not connected. Choose a radio to start.";
            return;
        }
        await ConnectAsync(choice);
    }

    /// <summary>The span a USB receiver opens at: the last one used, raised to its lowest.</summary>
    private static int UsbRate(int rate) => Math.Clamp(rate, SpanRatesUsb[0], SpanRatesUsb[^1]);

    private string? RememberedAntenna(RadioEntry r) =>
        r is { Usb: true, Serial: { } serial } && _settings.UsbAntennas.TryGetValue(serial, out var a) ? a : null;

    private async Task<bool> ConnectAsync(RadioChoice radio)
    {
        var client = _client!;
        ResetUnusableSlices();
        Status = $"Connecting to {radio.Label}…";
        var deadline = DateTime.UtcNow.AddMinutes(3);
        var preparingDeadline = DateTime.UtcNow.AddMinutes(30);   // far beyond the slowest machine
        while (true)
        {
            try
            {
                if (radio.TakeOver)
                {
                    Status = $"Taking over {radio.Label}…";
                    await client.ReclaimAsync(radio.Ip, radio.Protocol2, radio.BoardId, _settings.SampleRate, CancellationToken.None);
                }
                if (radio.Usb)
                    await client.ConnectUsbAsync(radio.Serial!, radio.Family, UsbRate(_settings.SampleRate), radio.Antenna, CancellationToken.None);
                // P2 reclaim already connected; P1 reclaim only freed the radio.
                else if (!(radio.TakeOver && radio.Protocol2))
                    await client.ConnectAsync(radio.Ip, radio.Protocol2, radio.BoardId, _settings.SampleRate, CancellationToken.None);
                break;
            }
            catch (StationException ex) when (ex.Status == HttpStatusCode.ServiceUnavailable)
            {
                // The engine bakes FFTW plans on first run; connect waits for it,
                // however long this machine takes. Any other refusal gets 3 minutes.
                var prep = await client.GetDspPrepAsync();
                if (DateTime.UtcNow >= (prep is { Building: true } ? preparingDeadline : deadline))
                {
                    Status = $"Could not connect to {radio.Label}: {ex.Message}";
                    return false;
                }
                Status = DspPrepViewModel.StatusLine(prep?.Status ?? "");
                await Task.Delay(1000);
            }
            catch (StationException ex) when (radio.TakeOver && ex.Status == HttpStatusCode.Conflict)
            {
                // The engine would not share the radio with a controller that is
                // still running. The status line is too short for what to do
                // about it, so it goes in the banner as well.
                Status = $"Take-over of {radio.Label} refused.";
                AlertIsWarning = false;
                AlertText = $"Take-over refused. {ex.Message}";
                return false;
            }
            catch (Exception ex)
            {
                Status = $"Could not connect to {radio.Label}: {ex.Message}";
                return false;
            }
        }

        // The radio is ours from here: a failure must let it go again, not
        // leave it connected with nothing showing.
        try
        {
            _radio = radio with { TakeOver = false };
            _settings.LastRadioIp = radio.Ip;
            _settings.LastRadioMac = radio.Mac;
            _settings.LastRadioP2 = radio.Protocol2;
            _settings.LastRadioKind = radio.Kind.ToString();
            _settings.LastRadioBoardId = radio.BoardId;
            if (radio is { Usb: true, Serial: { } serial, Antenna: { } antenna }) _settings.UsbAntennas[serial] = antenna;
            _settings.Save();

            // The engine's guard only runs when the user chose Block transmit.
            await Try(() => client.SetBandPlanGuardIgnoredAsync(_settings.GeneralCoverage || !_settings.BandPlanBlocks));
            if (_settings.TransverterOn is { } xvtr) await Try(() => client.SyncTransverterOnAsync(xvtr));
            await LoadTransvertersAsync();
            await LoadBandStripAsync();
            var state = await client.GetStateAsync();
            bool firstFilters = await ApplyFilterDefaultsAsync();
            await ApplyStateAsync(state);
            // The Mute button drives the engine's output mute, which a
            // reconnect without an engine restart keeps: make them agree.
            if (!DrmActive) await Try(() => client.SetMuteAsync(Muted));
            ActiveRx = 0;
            UpdateSlices(state);
            LoadSpanRates(radio.Kind, state.SampleRate);
            await LoadDisplayTuningAsync();
            await Try(() => client.SetDialPositionAsync(EffectiveDialPositionOf(0) / 100.0));
            await Try(() => client.SetAutoAgcOffsetAsync(AutoAgcOffsetDb));
            await LoadAntennasAsync();
            await LoadTransmitAsync(state);
            LoadPureSignal(state);
            ForgetPsCorrectionState();
            await LoadMonitorAsync();
            await Try(() => client.SetRxPanAsync(EngineRxPan, RxPanSides()));
            await LoadNotchesAsync();
            if (firstFilters && Filters.FirstOrDefault(f => f.SlotName == DefaultFilterSlot) is { } start)
                await SelectFilterAsync(start);
            await client.OpenStreamAsync();
            await LoadCwAsync();
            if (CwDecoderOn) await client.SetCwDecoderAsync(true);
            // The restart disconnects this client and connects again on a new
            // one, so stop here. True: it's handled, no radio picker.
            if (await ApplyRadioSpeakerAsync(client)) return true;
            await LoadFreeDvAsync();
            await LoadUsbReceiverAsync(radio);
            IsConnected = true;
            _connection++;
            CheckAttSource();   // the Rx2 jack's ATT baseline needs IsConnected
            LoadPsCorrectionForBand(force: true);   // needs IsConnected
            await LoadModeOptionsAsync();   // before the Mode popup's sliders can write defaults
            _lostRadio = false;
            _statePoll.Start();
            RadioLabel = radio.Label;
            Status = $"Connected to {radio.Label}";
            await StartG2PanelAsync();   // a G2's front panel through p2app; nothing on other radios
            return true;
        }
        catch (Exception ex)
        {
            await UnkeyAsync();
            try { await client.DisconnectAsync(radio.Kind); } catch (Exception) { }
            IsConnected = false;
            ForgetLoadedSettings();
            ForgetUsbReceiver();
            _statePoll.Stop();
            RadioLabel = "No radio";
            DisplayReset?.Invoke();
            Status = $"Could not finish connecting to {radio.Label}: {ex.Message}";
            return false;
        }
    }

    private async Task DisconnectAsync()
    {
        VoxOn = false;   // never live on a radio you've just reconnected to
        TurnDrmOff();
        EndPlacingNotch();
        if (_client is null || _radio is null) return;
        await UnkeyAsync();
        await StopG2PanelAsync();
        try { await _client.DisconnectAsync(_radio.Kind); } catch (Exception) { }
        IsConnected = false;
        ForgetLoadedSettings();
        ForgetUsbReceiver();
        _statePoll.Stop();
        RadioLabel = "No radio";
        (SignalDbm, PeakDbm, SUnits) = (-140, -140, "S0");
        DisplayReset?.Invoke();
    }

    private async Task ApplyStateAsync(StateDto s)
    {
        _applyingState = true;
        try
        {
            CanTransmit = s.TransmitAvailable;
            NoteLevelingState(s);
            ApplyRigLinkState(s);
            Diversity.Show(s.Diversity);
            SetVfoLocal(s.VfoHz);
            _cwPitch = s.CwPitchHz > 0 ? s.CwPitchHz : CwDefaults.PitchHz;
            _cwPitchFollowed = _cwPitch;
            (FilterLowHz, FilterHighHz) = FreeDvEdges(s.Mode, s.VfoHz, s.FilterLowHz, s.FilterHighHz);
            AfGainDb = s.RxAfGainDb;
            AttenDb = s.AttenDb;
            PreampOn = s.PreampOn;
            AutoAtt = s.AutoAttEnabled;
            var activeNr = RxSettingsOf(s, ActiveRx).Nr;
            Mark(NoiseBlankers, BlankerOf(activeNr));
            Mark(NoiseReductions, activeNr?.NrMode ?? NrMode.Off);
            AnfOn = activeNr?.AnfEnabled ?? false;
            ApfOn = activeNr?.ApfEnabled ?? false;
            AttOffsetDb = s.AttOffsetDb;
            AdcOverload = s.AdcOverloadWarning;
            if (!DrmActive) Muted = s.Rx1Muted;
            ZoomLevel = s.ZoomLevel;
            CtunOn = s.CtunEnabled;
            await SetModeLocalAsync(s.Mode, s.FilterPresetName);
        }
        finally
        {
            _applyingState = false;
        }
    }

    // ---- tuning ---------------------------------------------------------

    private void SetVfoLocal(long hz)
    {
        VfoHz = hz;
        var band = SimpleHPSDR.Band.Find(hz);
        foreach (var c in Bands) c.IsSelected = ReferenceEquals(c.Value, band);
        OnPropertyChanged(nameof(BandLabel));
        ShowAntennasForBand();
        NotifyLna();
    }

    /// <summary>Text of the blue Band button: the band the VFO is in, or
    /// "GEN" (general coverage) outside the ham bands.</summary>
    public string BandLabel => Bands.FirstOrDefault(c => c.IsSelected) is { } b
        ? ((Band)b.Value).Transverter || b.Label.EndsWith("cm") ? b.Label : $"{b.Label} m" : "GEN";

    /// <summary>Text of the blue Mode button.</summary>
    public string ModeLabel => LabelOf(Mode);
    private static string LabelOf(RxMode mode) => mode == RxMode.FreeDv ? FreeDvLabel : mode.ToString();

    public void TuneTo(long hz)
    {
        if (!IsConnected) return;
        if (VfoLocked)
        {
            Status = "VFO is locked.";
            return;
        }
        if (!SimpleHPSDR.Band.Tunable(hz)) hz = Math.Clamp(hz, SimpleHPSDR.Band.MinHfHz, SimpleHPSDR.Band.MaxHz);
        hz = KeepInsideSpan(hz);
        SetVfoLocal(hz);
        if (SimpleHPSDR.Band.Find(hz) is { } band) _settings.BandMemory[band.Name] = hz;
        _vfoSenders[ActiveRx].Send(hz);
    }

    /// <summary>Wheel tuning: snap to the step grid, then move by whole steps.</summary>
    public void TuneBySteps(int steps)
    {
        // Zero (a trackpad still adding up to a click) must not move the
        // dial: off-step, the rounding below would snap it up one step.
        if (steps == 0) return;
        long step = StepHz;
        long floor = VfoHz - VfoHz % step;
        TuneTo(floor == VfoHz ? VfoHz + steps * step
            : steps > 0 ? floor + steps * step
            : floor + (steps + 1) * step);
    }

    /// <summary>Wheel over one VFO digit: move that digit, leaving the ones
    /// below it alone.</summary>
    public void TuneDigit(int place, int steps)
    {
        if (steps == 0 || place is < 0 or > 10) return;   // to the 10 GHz digit (transverters)
        long unit = (long)Math.Pow(10, place);
        long hz = VfoHz + steps * unit;
        if (!SimpleHPSDR.Band.Tunable(hz)) return;
        TuneTo(hz);
    }

    public bool SnapClickToStep => _settings.SnapClickToStep;

    public void ToggleSnapClickToStep()
    {
        _settings.SnapClickToStep = !_settings.SnapClickToStep;
        _settings.Save();
        OnPropertyChanged(nameof(SnapClickToStep));
        Status = _settings.SnapClickToStep
            ? $"Panadapter clicks snap to the {StepLabel} step."
            : "Panadapter clicks tune to the exact frequency.";
    }

    /// <summary>A panadapter click's frequency, rounded to the step when snapping is on.</summary>
    public long ClickFrequency(long hz)
    {
        if (!_settings.SnapClickToStep || StepHz <= 1) return hz;
        long step = StepHz;
        return (long)Math.Round(hz / (double)step, MidpointRounding.AwayFromZero) * step;
    }

    public void BeginFrequencyEntry()
    {
        if (!IsConnected) return;
        HoverDigitPlace = -1;   // the readout hides, so it never sees the pointer leave
        FrequencyEntry = "";
        EditingFrequency = true;
    }

    public void CancelFrequencyEntry()
    {
        EditingFrequency = false;
        FrequencyEntry = "";
    }

    [RelayCommand]
    private void EnterFrequency()
    {
        if (TryTypedHz(FrequencyEntry, out long hz)) TuneTo(hz);
        CancelFrequencyEntry();
    }

    /// <summary>A typed frequency in Hz: kHz ("14074", "7074.5") or MHz ("14.074",
    /// and "144.2" on a transverter band or a receiver that tunes there). Out of range says so in the status line.</summary>
    private bool TryTypedHz(string typed, out long hz)
    {
        hz = 0;
        var text = typed.Trim().Replace(',', '.');
        if (!double.TryParse(text, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var v)
            || SimpleHPSDR.Band.FromTyped(v, point: text.Contains('.')) is not { } got) return false;
        if (!SimpleHPSDR.Band.Tunable(got)) { Status = SimpleHPSDR.Band.RangeHint; return false; }
        hz = got;
        return true;
    }

    private void SelectStep(int hz)
    {
        _settings.TuneStepHz = hz;
        _settings.Save();
        Mark(TuneSteps, hz);
        OnPropertyChanged(nameof(StepHz));
        NotifyFrequencyDigits();
        OnPropertyChanged(nameof(StepLabel));
    }

    private void NotifyZoomSpan()
    {
        OnPropertyChanged(nameof(ZoomLabel));
        OnPropertyChanged(nameof(ZoomSpanText));
    }

    /// <summary>One zoom step, about a fifth narrower or wider. For the zoom
    /// buttons, Ctrl+wheel and pinching.</summary>
    public void ZoomStep(int dir) => ZoomStep(ZoomRx, dir);

    /// <summary>The same on one panadapter (0 = RX1's, 1 = RX2's): Ctrl+wheel or a pinch over it.</summary>
    public void ZoomStep(int rx, int dir)
    {
        if (dir == 0 || !IsConnected) return;
        if (!ShowPanadapterB) rx = 0;
        double slider = Math.Clamp(Math.Log2(_zoomFine[rx]) + 0.25 * Math.Sign(dir), 0, ZoomSliderMax);
        SetZoomFine(rx, Math.Pow(2, slider));
    }

    /// <summary>Full span, or back to the last zoomed span.</summary>
    [RelayCommand]
    private void ToggleZoom() => SetZoomFine(ZoomRx, ZoomOn ? 1 : Math.Clamp(LastZoomedFine(ZoomRx), 1.25, MaxZoom));

    private bool _settingZoom;

    private void SetZoom(int rx, int level)
    {
        if (!IsConnected) return;
        if (rx == 1)
        {
            _zoomLevelB = level;
            (_zoomSenderB ??= new Latest<int>(async z =>
            {
                await _client!.SetReceiverAsync(PanPrimary(1), new ReceiverSetRequest(ZoomLevel: z));
                await CenterOnDialAsync(1);
            })).Send(level);
            return;
        }
        _settingZoom = true;
        try { ZoomLevel = level; }
        finally { _settingZoom = false; }
        (_zoomSender ??= new Latest<int>(async z =>
        {
            await _client!.SetZoomAsync(z);
            // A2 is drawn at pan A's zoom, so its engine zoom is kept in step.
            await SyncSecondaryZoom(0);
            await CenterOnDialAsync(0);
        })).Send(level);
    }

    [RelayCommand]
    private void ToggleCtun() => CtunOn = !CtunOn;

    partial void OnCtunOnChanged(bool value)
    {
        // RX2's Centre offset applies only with CTUN on, and an off-centre
        // dial needs a wider engine picture: re-pick pan B's level, whichever
        // side changed CTUN.
        if (IsConnected && ShowPanadapterB) SettleZoomSoon(1, afterMs: 50);
        if (_applyingState || !IsConnected) return;
        _ = Try(async () =>
        {
            await _client!.SetCtunAsync(value);
            // The offset only applies with CTUN on: recentre for the new state.
            SendDialPosition();
        });
    }

    // ---- mode and filter ------------------------------------------------

    private async Task ChangeModeAsync(RxMode mode)
    {
        if (!IsConnected) return;
        await Try(() => SendModeAsync(mode));
        var s = await _client!.GetStateAsync();
        UpdateSlices(s);
        var a = ActiveOf(s);
        FilterLowHz = a.Low;
        FilterHighHz = a.High;
        await SetModeLocalAsync(a.Mode, a.Preset);
        await Try(() => FollowRxFilterAsync());
    }

    /// <summary>The flat mode endpoint serves slices 0 and 1 (it 400s above
    /// that); slices 2+ exist only on the receiver endpoint.</summary>
    private Task SendModeAsync(RxMode mode) => ActiveRx >= 2
        ? _client!.SetReceiverAsync(ActiveRx, new ReceiverSetRequest(Mode: mode))
        : _client!.SetModeAsync(mode, ActiveRx);

    /// <summary>The flat filter endpoint serves slices 0 and 1 (it 400s above
    /// that); slices 2+ exist only on the receiver endpoint.</summary>
    private Task SendFilterAsync(int low, int high, string? preset, int? forRx = null)
    {
        int rx = forRx ?? ActiveRx;
        return rx >= 2
            ? _client!.SetReceiverAsync(rx, new ReceiverSetRequest(
                FilterLowHz: low, FilterHighHz: high, FilterPresetName: preset))
            : _client!.SetFilterAsync(low, high, preset, rx);
    }

    private async Task SetModeLocalAsync(RxMode mode, string? presetName)
    {
        Mode = mode;
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(ModeIsAm));
        OnPropertyChanged(nameof(ModeIsFm));
        OnPropertyChanged(nameof(ModeIsCw));
        if (!ModeIsCw) ReleaseCwKeys();
        UpdatePsStatus();
        NoteStudioBypass();
        OnPropertyChanged(nameof(ModeHasNoOptions));
        Mark(Modes, mode);
        OnPropertyChanged(nameof(ModeLabel));
        NoteBypassed();
        FollowFreeDvMode(mode);

        await LoadFilterSlotsAsync(mode, presetName);
    }

    private async Task LoadFilterSlotsAsync(RxMode mode, string? selectedSlot)
    {
        FilterPreset[] presets = [];
        try { presets = await _client!.GetFilterPresetsAsync(mode); } catch (Exception) { }
        _filterLabels[mode] = presets.Where(p => FilterSlotNames.Contains(p.SlotName))
            .ToDictionary(p => p.SlotName, p => p.Label);
        Filters.Clear();
        foreach (var p in presets.Where(p => FilterSlotNames.Contains(p.SlotName)))
            Filters.Add(new FilterSlot(mode, p, SelectFilterAsync, SaveFilterAsync, ResetFilterAsync)
            {
                IsSelected = p.SlotName == selectedSlot,
                FreeDvLower = FreeDvLowerAt(VfoHz),
            });
    }

    private async Task SelectFilterAsync(FilterSlot slot)
    {
        foreach (var f in Filters) f.IsSelected = ReferenceEquals(f, slot);
        var p = slot.Preset;
        (FilterLowHz, FilterHighHz) = FreeDvEdges(slot.Mode, VfoHz, p.LowHz, p.HighHz);
        await Try(async () =>
        {
            await SendFilterAsync(p.LowHz, p.HighHz, p.SlotName);
            NoteFilterSent(ActiveRx, p.LowHz, p.HighHz, p.SlotName);
            await FollowRxFilterAsync();
        });
    }

    private Latest<(int Rx, int Low, int High)>? _filterDragSender;

    /// <summary>A passband edge dragged on the filter scope: a custom filter
    /// for the active receiver (no slot lit).</summary>
    public void DragFilter(int low, int high)
    {
        if (!IsConnected) return;
        FilterLowHz = low;
        FilterHighHz = high;
        foreach (var f in Filters) f.IsSelected = false;
        // The receiver dragged on goes with the edges, in case another is active when they go.
        _filterDragSender ??= new Latest<(int Rx, int Low, int High)>(async e =>
        {
            await SendFilterAsync(e.Low, e.High, null, e.Rx);
            NoteFilterSent(e.Rx, e.Low, e.High, null);
            await FollowRxFilterAsync();
        });
        _filterDragSender.Send((ActiveRx, low, high));
    }

    /// <summary>Store an edited slot in the engine (per mode); if it's the
    /// filter in use, apply the new edges at once.</summary>
    private async Task SaveFilterAsync(FilterSlot slot)
    {
        var (lo, hi) = slot.EngineEdges;
        var label = string.IsNullOrWhiteSpace(slot.EditLabel) ? slot.Label : slot.EditLabel.Trim();
        if (hi - lo < 50)
        {
            Status = "Filter not saved: it must be at least 50 Hz wide.";
            return;
        }
        await Try(async () =>
        {
            await _client!.WriteFilterPresetAsync(slot.Mode, slot.SlotName, lo, hi, label);
            await AfterFilterEditAsync(slot);
            Status = $"Filter {slot.SlotName} saved as \"{label}\" ({slot.EditLowHz:0}-{slot.EditHighHz:0} Hz).";
        });
    }

    // The default SSB buttons as lower-sideband edges; USB is the mirror image.
    // The engine's own defaults stand for every other mode.
    private static readonly (string Slot, string Label, int Low, int High)[] DefaultSsbFilters =
    [
        ("F1", "5.0k", -5000, -63), ("F2", "4k", -4000, -63), ("F3", "3.5k", -3500, -63),
        ("F4", "3k", -3000, -80), ("F5", "2.8k", -2800, -100),
    ];
    private const string DefaultFilterSlot = "F2";
    public const string GeneralCoverageName = "General Coverage (no restrictions)";
    private const string DefaultBandPlan = "IARU_R2", UnchosenBandPlan = "IARU_R1";

    // AM and SAM; the widths are the whole passband. Raise the version when
    // these change so existing installs get them.
    private const int AmFilterDefaultsVersion = 2;
    private static readonly (string Slot, string Label, int Low, int High)[] DefaultAmFilters =
    [
        ("F1", "20k", -10000, 10000), ("F2", "18k", -9000, 9000), ("F3", "10k", -5000, 5000),
        ("F4", "8k", -4000, 4000), ("F5", "6k", -3000, 3000),
    ];

    private Task WriteDefaultFilterAsync(RxMode mode, (string Slot, string Label, int Low, int High) f) =>
        mode == RxMode.LSB
            ? _client!.WriteFilterPresetAsync(mode, f.Slot, f.Low, f.High, f.Label)
            : _client!.WriteFilterPresetAsync(mode, f.Slot, -f.High, -f.Low, f.Label);

    /// <summary>Once per install. True if it ran, so the start filter gets chosen.</summary>
    private async Task<bool> ApplyFilterDefaultsAsync()
    {
        if (_settings.AmFilterDefaultsVersion < AmFilterDefaultsVersion)
            await Try(async () =>
            {
                foreach (var mode in new[] { RxMode.AM, RxMode.SAM })
                    foreach (var f in DefaultAmFilters)
                        await _client!.WriteFilterPresetAsync(mode, f.Slot, f.Low, f.High, f.Label);
                _settings.AmFilterDefaultsVersion = AmFilterDefaultsVersion;
                _settings.Save();
            });
        if (_settings.FilterDefaultsApplied) return false;
        await Try(async () =>
        {
            foreach (var mode in new[] { RxMode.LSB, RxMode.USB })
                foreach (var f in DefaultSsbFilters)
                    await WriteDefaultFilterAsync(mode, f);
            _settings.FilterDefaultsApplied = true;
            _settings.Save();
        });
        return _settings.FilterDefaultsApplied;
    }

    private async Task ResetFilterAsync(FilterSlot slot)
    {
        await Try(async () =>
        {
            if (slot.Mode is RxMode.LSB or RxMode.USB && DefaultSsbFilters.Any(f => f.Slot == slot.SlotName))
                await WriteDefaultFilterAsync(slot.Mode, DefaultSsbFilters.First(f => f.Slot == slot.SlotName));
            else if (slot.Mode is RxMode.AM or RxMode.SAM && DefaultAmFilters.Any(f => f.Slot == slot.SlotName))
            {
                var f = DefaultAmFilters.First(d => d.Slot == slot.SlotName);
                await _client!.WriteFilterPresetAsync(slot.Mode, f.Slot, f.Low, f.High, f.Label);
            }
            else
                await _client!.ResetFilterPresetAsync(slot.Mode, slot.SlotName);
            await AfterFilterEditAsync(slot);
            Status = $"Filter {slot.SlotName} reset to its default.";
        });
    }

    private async Task AfterFilterEditAsync(FilterSlot slot)
    {
        string? selected = Filters.FirstOrDefault(f => f.IsSelected)?.SlotName;
        await LoadFilterSlotsAsync(slot.Mode, selected);
        if (selected == slot.SlotName && Filters.FirstOrDefault(f => f.SlotName == selected) is { } now)
            await SelectFilterAsync(now);
    }

    // ---- S-meter trim ---------------------------------------------------

    private Latest<double>? _trimSender;
    private bool _applyingTrim;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(SMeterTrimText))]
    private double _sMeterTrimDb;
    public string SMeterTrimText => $"{SMeterTrimDb:+0.0;-0.0;0.0} dB";

    /// <summary>Right-click on the meter: read the trim the engine has.</summary>
    public async Task LoadSMeterTrimAsync()
    {
        if (!IsConnected) return;
        await Try(async () =>
        {
            double db = await _client!.GetSMeterTrimAsync();
            _applyingTrim = true;
            SMeterTrimDb = db;
            _applyingTrim = false;
        });
    }

    partial void OnSMeterTrimDbChanged(double value)
    {
        if (_applyingTrim || !IsConnected) return;
        _trimSender ??= new Latest<double>(db => _client!.SetSMeterTrimAsync(db));
        _trimSender.Send(Math.Round(value * 2) / 2);
    }

    [RelayCommand]
    private void ResetSMeterTrim() => SMeterTrimDb = 0;

    // ---- audio and front end -------------------------------------------

    partial void OnAfGainDbChanged(double value)
    {
        UpdateDrmVolume();
        OnPropertyChanged(nameof(AfGainText));
        if (!_applyingState && IsConnected) _afSender.Send(Math.Round(value));
    }

    partial void OnAttenDbChanged(double value)
    {
        OnPropertyChanged(nameof(AttenText));
        OnPropertyChanged(nameof(PreLabel));
        OnPropertyChanged(nameof(RfText));
        if (_applyingState || !IsConnected) return;
        if (AttOnRx2Jack)
        {
            _att1Sender.Send((int)Math.Round(value));
            _diversity?.ShowJackAtt((int)Math.Round(value));
        }
        else _attSender.Send((int)Math.Round(value));
    }

    private Task SelectNbAsync(Blanker mode)
    {
        Mark(NoiseBlankers, mode);
        return UpdateNrAsync(nr => WithBlanker(nr, mode));
    }

    private Task SelectNrAsync(NrMode mode)
    {
        Mark(NoiseReductions, mode);
        return UpdateNrAsync(nr => nr with { NrMode = mode });
    }

    // The engine takes the whole NR/NB config, so read the active receiver's,
    // change one field, and send it back. If the engine refuses (e.g. NR3
    // without a model), show what it actually applied.
    private async Task UpdateNrAsync(Func<NrConfig, NrConfig> change)
    {
        if (!IsConnected) return;
        int rx = ActiveRx;   // the receiver clicked on, even if another is active by the time it goes
        await Try(async () =>
        {
            var s = await _client!.GetStateAsync();
            var nr = RxSettingsOf(s, rx).Nr ?? new NrConfig();
            await SendNrAsync(change(nr), rx);
        });
        await Try(async () =>
        {
            var s = await _client!.GetStateAsync();
            var applied = RxSettingsOf(s, rx).Nr ?? new NrConfig();
            if (rx == ActiveRx)
            {
                Mark(NoiseBlankers, BlankerOf(applied));
                Mark(NoiseReductions, applied.NrMode);
                AnfOn = applied.AnfEnabled;
                ApfOn = applied.ApfEnabled ?? false;
            }
            NoteNrSent(rx, applied);
        });
    }

    // The new state is taken at the click, not after the read, when another slice may be active.
    [RelayCommand]
    private Task ToggleApfAsync()
    {
        bool on = !ApfOn;
        return UpdateNrAsync(nr => nr with { ApfEnabled = on });
    }

    [RelayCommand]
    private Task ToggleAnfAsync()
    {
        bool on = !AnfOn;
        return UpdateNrAsync(nr => nr with { AnfEnabled = on });
    }

    partial void OnAutoAttChanged(bool value)
    {
        if (!_applyingState && IsConnected) _ = Try(() => _client!.SetAutoAttAsync(value));
    }

    partial void OnPreampOnChanged(bool value)
    {
        if (!_applyingState && IsConnected) _ = Try(() => _client!.SetPreampAsync(value));
    }

    partial void OnMutedChanged(bool value)
    {
        if (DrmActive) UpdateDrmVolume();   // the engine stays muted for DRM
        else if (!_applyingState && IsConnected) _ = Try(() => _client!.SetMuteAsync(value));
    }

    // Display frames arrive at 30/s on the socket thread. Queue them and drain
    // in one UI pass, so a busy UI thread can't stack up separate dispatches
    // that then replay in a burst. The queue is bounded; on overflow the
    // oldest frame goes.
    private void QueueFrame(DisplayFrame f)
    {
        // The pans draw their first slices' streams (A1, B1); the other
        // receivers' frames only feed the filter close-up when they're active.
        if (f.RxId >= MaxSlices) return;
        _frames.Enqueue(f);
        while (_frames.Count > 8 && _frames.TryDequeue(out _)) UiStats.FrameDropped();
        if (Interlocked.Exchange(ref _framesScheduled, 1) == 0)
            Dispatcher.UIThread.Post(DrainFrames, DispatcherPriority.Render);
    }

    private void DrainFrames()
    {
        _framesScheduled = 0;
        while (_frames.TryDequeue(out var f))
        {
            UiStats.FrameApplied();
            // RX2's frames are centred on its stream, which B2 shares.
            if (f.RxId == 1) NoteStreamCentre(1, f.CenterHz);
            Display?.Invoke(f);
            FeedImd(f);
        }
        CheckOutOfSpan();
    }

    private bool _polling;

    // Auto-ATT, the overload flag and engine-side mode changes have no
    // frame of their own, so poll.
    private async Task PollStateAsync()
    {
        if (!IsConnected || _client is null) return;
        // A poll slower than the timer must not overlap the next one.
        if (_polling) return;
        _polling = true;
        try
        {
            var s = await _client.GetStateAsync();
            // Another SimpleHPSDR took the radio over: the engine let it go
            // (two controllers make the radio's relays chatter), so follow.
            if (s.Status == ConnectionStatus.Disconnected
                && await _client.GetTakenOverByAsync() is { } taker)
            {
                var label = _radio?.Label ?? RadioLabel;
                ClearKeyButtons();
                await DisconnectAsync();
                Status = $"The computer at {taker} took over {label}. Choose a radio to connect again.";
                return;
            }
            // A USB receiver that dropped off USB and didn't come back within the
            // engine's two tries: the engine has let it go, so stop showing it.
            if (s.Status == ConnectionStatus.Disconnected && _radio is { Usb: true } usb)
            {
                await DisconnectAsync();
                Status = $"{usb.Label} stopped: it dropped off USB or its service failed. Plug it back in, then Choose radio.";
                AlertIsWarning = false;   // stays up until dismissed
                AlertText = Status;
                return;
            }
            CanTransmit = s.TransmitAvailable;
            NoteLevelingState(s);
            ApplyRigLinkState(s);
            await PollUsbReceiverAsync();
            // The levels too: the engine recalls its own on a band or mode
            // change. Not just after a change here, which it may not have yet.
            ApplyTxLimits(s, levelsToo: !TxEditedLately);
            // Config > Amp's choice of output, kept in step (it lives in the engine).
            if (s.AmpKeyPin != WantedAmpKeyPin && !IsTransmitting) await Try(() => _client.SetAmpKeyPinAsync(WantedAmpKeyPin));
            _ = WatchAmpAsync();
            _ = WatchIoBoardAsync();
            if (AttOnRx2Jack) await ShowRx2JackAttAsync();
            else
            {
                AttOffsetDb = s.AttOffsetDb;
                AdcOverload = s.AdcOverloadWarning;
            }
            PollPureSignal(s);
            Diversity.Show(s.Diversity);
            UpdateSlices(s);
            _ = SyncCwIdAsync();
            // The engine can change mode itself (it remembers a mode per
            // frequency range), so follow it, filters included.
            var a = ActiveOf(s);
            if (a.Mode != Mode)
            {
                FilterLowHz = a.Low;
                FilterHighHz = a.High;
                await SetModeLocalAsync(a.Mode, a.Preset);
            }
        }
        catch (Exception) { }
        finally { _polling = false; }
    }

    private void UpdateMeter(float dbm)
    {
        TrackSquelchMark(dbm);
        // Peak of the RMS reading, held 3 s, then it follows the signal again.
        var now = DateTime.UtcNow;
        if (dbm >= PeakDbm || now - _peakAt > PeakHold)
        {
            PeakDbm = dbm;
            _peakAt = now;
        }

        // Fast attack, slower release, like an analogue meter.
        double k = dbm > SignalDbm ? 0.6 : 0.2;
        dbm = (float)(SignalDbm + (dbm - SignalDbm) * k);
        SignalDbm = dbm;
        SUnits = ToSUnits(dbm);
    }

    // S9 = -73 dBm, 6 dB per S-unit below it.
    private static string ToSUnits(double dbm) => dbm >= -73
        ? $"S9+{Math.Max(0, Math.Round(dbm + 73)):0}"
        : $"S{Math.Clamp((int)Math.Round(9 + (dbm + 73) / 6), 0, 9)}";

    // ---- helpers --------------------------------------------------------

    private static void Mark(IEnumerable<Choice> choices, object value)
    {
        foreach (var c in choices) c.IsSelected = Equals(c.Value, value);
    }

    private async Task Try(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { Status = ex.Message; }
    }

    private int _disposed;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        // Each step on its own: a throw in one must not skip the radio
        // disconnect or stopping the engine.
        try { RememberBandMode(); } catch (Exception) { }
        try { _settings.SaveNow(); } catch (Exception) { }
        try { _statePoll.Stop(); } catch (InvalidOperationException) { }  // signal thread
        try { _clockTimer.Stop(); _cpuTimer.Stop(); } catch (InvalidOperationException) { }
        try { UnkeyForShutdown(); } catch (Exception) { }
        try { StopG2PanelForShutdown(); } catch (Exception) { }
        try { _dial.Stop(); } catch (Exception) { }   // gives the dial its own keys and volume back
        if (_client is not null && _radio is not null)
        {
            var (client, kind) = (_client, _radio.Kind);
            // A USB receiver takes about 1.5 s to stop (SDRplay's own stop).
            try { Task.Run(() => client.DisconnectAsync(kind)).Wait(TimeSpan.FromSeconds(kind == RadioKind.Usb ? 3 : 2)); }
            catch (Exception) { }
        }
        try { _keyer?.Dispose(); } catch (Exception) { }
        if (DrmActive && _ctunBeforeDrm && _client is { } engine)   // the engine remembers it
            try { Task.Run(() => engine.SetCtunAsync(true)).Wait(TimeSpan.FromSeconds(1)); } catch (Exception) { }
        try { StopDrmDecoder(); } catch (Exception) { }
        try { _client?.Dispose(); } catch (Exception) { }
        _engine.Dispose();
    }
}

/// <summary>
/// Sends only the newest value: while one request is in flight, later values
/// replace each other, so fast wheel or slider moves never queue up.
/// </summary>
internal sealed class Latest<T>(Func<T, Task> send) where T : struct
{
    private T? _pending;
    public bool Busy { get; private set; }

    public async void Send(T value)
    {
        _pending = value;
        if (Busy) return;
        Busy = true;
        try
        {
            while (_pending is { } v)
            {
                _pending = null;
                try { await send(v); } catch (Exception) { }
            }
        }
        finally
        {
            Busy = false;
        }
        if (_pending is { } late) Send(late);   // arrived as the loop ended
    }
}
