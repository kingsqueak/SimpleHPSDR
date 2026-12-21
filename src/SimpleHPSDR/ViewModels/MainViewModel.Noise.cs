using SimpleHPSDR.Contracts;

namespace SimpleHPSDR.ViewModels;

/// <summary>Right-click settings for the NB and NR buttons. The engine takes
/// the whole NrConfig, so a change reads the active receiver's current one,
/// applies the fields the operator touched, and sends it back. Defaults
/// and ranges are the engine's (Thetis's). NR1 and NR3 have nothing to adjust:
/// NR1's values are fixed in the engine and NR3 only takes a model file.</summary>
/// <summary>The NB button's choices. NB1 and NB2 are the engine's NbMode;
/// SNB is its own switch in the engine (SnbEnabled), offered here as a fourth
/// choice so one blanker is on at a time. The numbers are stored in band
/// memories (0 to 2 were NbMode before SNB was added), so they stay fixed.</summary>
public enum Blanker : byte { Off, Nb1, Nb2, Snb }

public sealed partial class MainViewModel
{
    /// <summary>Which blanker a noise block has on. If the engine has NB and
    /// SNB both on (set from elsewhere), NB is shown.</summary>
    internal static Blanker BlankerOf(NrConfig? nr) => nr switch
    {
        null => Blanker.Off,
        { NbMode: NbMode.Nb1 } => Blanker.Nb1,
        { NbMode: NbMode.Nb2 } => Blanker.Nb2,
        { SnbEnabled: true } => Blanker.Snb,
        _ => Blanker.Off,
    };

    /// <summary>A noise block with just this blanker on.</summary>
    internal static NrConfig WithBlanker(NrConfig nr, Blanker b) => nr with
    {
        NbMode = b switch { Blanker.Nb1 => NbMode.Nb1, Blanker.Nb2 => NbMode.Nb2, _ => NbMode.Off },
        SnbEnabled = b == Blanker.Snb,
    };

    private Latest<int>? _noiseSender;
    private NoisePanel[] _noisePanels = [];

    /// <summary>NB and NR are one dropdown each: what's on, lit when something is.</summary>
    public string NbLabel => NoiseBlankers.FirstOrDefault(c => c.IsSelected)?.Label ?? "Off";
    public bool NbOn => NbLabel != "Off";
    public string NrLabel => NoiseReductions.FirstOrDefault(c => c.IsSelected)?.Label ?? "Off";
    public bool NrOn => NrLabel != "Off";

    // The engine leaves NB, NR, ANF and the squelch out in the digital modes, so
    // a decoder gets plain audio. A button that is on there is dimmed, not lit.
    private bool NoiseToolsBypassed => Mode is RxMode.DIGU or RxMode.DIGL or RxMode.FreeDv;

    // What runs on the mixed audio of all slices (the adaptive squelch and RX Lev)
    // goes by A1's mode instead, and FreeDV doesn't switch it off.
    private bool MixBypassed =>
        (ActiveRx == 0 ? Mode : _slices[0]?.Mode ?? Mode) is RxMode.DIGU or RxMode.DIGL;

    public bool NbBypassed => NbOn && NoiseToolsBypassed;
    public bool NbLit => NbOn && !NbBypassed;
    public string NbTip => NbBypassed
        ? $"{NbLabel} is chosen but not working: noise blankers are off in {ModeLabel}. It comes back in other modes."
        : "Noise blanker for impulse noise. Right-click for its settings.";

    public bool NrBypassed => NrOn && NoiseToolsBypassed;
    public bool NrLit => NrOn && !NrBypassed;
    public string NrTip => NrBypassed
        ? $"{NrLabel} is chosen but not working: noise reduction is off in {ModeLabel}. It comes back in other modes."
        : "Noise reduction. Right-click for its settings.";

    public bool AnfBypassed => AnfOn && NoiseToolsBypassed;
    public bool AnfLit => AnfOn && !AnfBypassed;
    public string AnfTip => AnfBypassed
        ? $"ANF is on but not working: the notches are off in {ModeLabel}. It comes back in other modes."
        : "Automatic notch filter, for steady tones. Right-click for manual notches.";

    /// <summary>The fixed squelch runs on each slice and goes by that slice's mode.
    /// The adaptive one is a single gate on the mixed audio, which the engine
    /// switches by A1's mode: off in DIGU and DIGL, but not in FreeDV. In FM the
    /// slice has FM's own squelch either way.</summary>
    public bool SquelchBypassed => SquelchOn && (SquelchAdaptive && Mode != RxMode.FM
        ? MixBypassed
        : NoiseToolsBypassed);
    public bool SquelchLit => SquelchOn && !SquelchBypassed;
    public string SquelchTip => !SquelchBypassed
        ? "Squelch: click on or off, right-click for the level (blue = on). One setting, shared by both receivers."
        : NoiseToolsBypassed
            ? $"Squelch is on but not working: it is off in {ModeLabel}. It comes back in other modes."
            : "Squelch is on but not working: adaptive squelch goes by slice A1, which is in a digital mode.";

    public bool RxLevelerBypassed => RxLevelerOn && MixBypassed;
    public bool RxLevelerLit => RxLevelerOn && !RxLevelerBypassed;
    public string RxLevelerTip => !RxLevelerBypassed
        ? "RX leveler: brings weak stations up to a steady listening level (blue = on). Right-click for its settings. One setting, shared by both receivers."
        : "RX Lev is on but not working: it goes by slice A1, which is in a digital mode. It comes back in other modes.";

    /// <summary>The receive EQ runs on each slice, so it goes by the slice's own mode.</summary>
    public bool RxEqBypassed => RxEqOn && NoiseToolsBypassed;
    public bool RxEqLit => RxEqOn && !RxEqBypassed;
    public string RxEqTip => !RxEqBypassed
        ? "AF: click to turn the receive EQ on or off (blue = on). Right-click to shape it. One curve, shared by both receivers."
        : $"The receive EQ is on but not working: it is off in {ModeLabel}. It comes back in other modes.";

    /// <summary>A setting or a mode changed: redraw the buttons above.</summary>
    private void NoteBypassed()
    {
        foreach (var name in BypassProperties) OnPropertyChanged(name);
    }

    private static readonly string[] BypassProperties =
    [
        nameof(NbBypassed), nameof(NbLit), nameof(NbTip), nameof(NrBypassed), nameof(NrLit), nameof(NrTip),
        nameof(AnfBypassed), nameof(AnfLit), nameof(AnfTip), nameof(SquelchBypassed), nameof(SquelchLit), nameof(SquelchTip),
        nameof(RxLevelerBypassed), nameof(RxLevelerLit), nameof(RxLevelerTip), nameof(RxEqBypassed), nameof(RxEqLit), nameof(RxEqTip),
    ];

    private NoisePanel? _lastNrPanel;

    /// <summary>Right-click on NB: the blanker that's on, or the last one with NB off.</summary>
    public NoisePanel NbParams =>
        NoiseBlankers.FirstOrDefault(c => c.IsSelected)?.Params ?? _lastNbPanel
        ?? NoiseBlankers.First(c => Equals(c.Value, Blanker.Nb1)).Params!;
    private NoisePanel? _lastNbPanel;

    /// <summary>Right-click on NR: the one that's on, or the last one with NR off.</summary>
    public NoisePanel NrParams =>
        NoiseReductions.FirstOrDefault(c => c.IsSelected)?.Params ?? _lastNrPanel
        ?? NoiseReductions.First(c => Equals(c.Value, NrMode.Emnr)).Params!;

    /// <summary>Right-click on APF: the CW audio peak filter's settings. Its
    /// centre is the CW pitch plus Tune, so it follows the pitch control.</summary>
    public NoisePanel ApfParams => _apfPanel ??= Panel(new NoisePanel("APF (CW audio peak filter)",
        "A narrow peak in the receive audio at your CW pitch, to lift one signal out of the noise or away "
        + "from its neighbours. It works in CWU and CWL only and follows the CW pitch. "
        + "Rest the pointer on a setting for what it does.",
        new NoiseParam
        {
            Label = "Width", Default = 100, Min = 10, Max = 300, Step = 5, Unit = " Hz",
            Tip = "How wide the peak is, about 3 dB down at the edges. Narrow digs a weak signal out but rings "
                  + "on fast keying and needs careful tuning; 50 to 100 Hz suits most signals.",
            Read = n => n.ApfWidthHz ?? 100, Write = (n, v) => n with { ApfWidthHz = Math.Round(v) },
        },
        new NoiseParam
        {
            Label = "Gain", Default = 6, Max = 18, Unit = " dB",
            Tip = "How much louder a signal at the centre of the peak is made. Signals away from the peak "
                  + "are cut whatever this is set to.",
            Read = n => n.ApfGainDb ?? 6, Write = (n, v) => n with { ApfGainDb = Math.Round(v) },
        },
        new NoiseParam
        {
            Label = "Tune", Default = 0, Min = -250, Max = 250, Step = 5, Unit = " Hz",
            Tip = "Moves the peak above or below the CW pitch, for a station that is a little off frequency "
                  + "when you don't want to retune. 0 puts it on the pitch.",
            Read = n => n.ApfTuneHz ?? 0, Write = (n, v) => n with { ApfTuneHz = Math.Round(v) },
        }));
    private NoisePanel? _apfPanel;

    private void WireNoiseButtons()
    {
        foreach (var c in NoiseBlankers)
            c.PropertyChanged += (_, _) =>
            {
                if (c is { IsSelected: true, Params: { } panel } && panel != _lastNbPanel)
                {
                    // The other blanker's settings take the popup's place (it can
                    // be open on the touch layout): show what the engine has.
                    _lastNbPanel = panel;
                    OnPropertyChanged(nameof(NbParams));
                    _ = LoadNoisePanelAsync(panel);
                }
                OnPropertyChanged(nameof(NbLabel));
                OnPropertyChanged(nameof(NbOn));
                NoteBypassed();
            };
        foreach (var c in NoiseReductions)
            c.PropertyChanged += (_, _) =>
            {
                if (c is { IsSelected: true, Params: { } panel }) _lastNrPanel = panel;
                OnPropertyChanged(nameof(NrLabel));
                OnPropertyChanged(nameof(NrOn));
                NoteBypassed();
                OnPropertyChanged(nameof(NrParams));
            };
    }

    // WDSP's blankers take slew, lead and hang up to 2 ms; the engine clamps too.
    private const double NbTimeMinMs = 0.01, NbTimeMaxMs = 2, NbTimeDefaultMs = 0.05;

    /// <summary>The threshold both blankers share: one row, in both panels, so a
    /// change in one is the value the other shows and sends.</summary>
    private NoiseParam NbThresholdRow => _nbThresholdRow ??= new NoiseParam
    {
        Label = "Threshold", Default = 20, Max = 100,
        Tip = "How far a sample must stand above the average level to count as a noise pulse. "
              + "Lower blanks more, and too low starts to chop strong signals. NB1 and NB2 share it.",
        Read = n => n.NbThreshold, Write = (n, v) => n with { NbThreshold = v },
    };
    private NoiseParam? _nbThresholdRow;
    /// <summary>NB1 and NB2's shared threshold, for the retro panel's NB LEVEL knob.</summary>
    public NoiseParam NbThreshold => NbThresholdRow;

    private static NoiseParam NbTime(string label, string tip,
        Func<NrConfig, double?> read, Func<NrConfig, double, NrConfig> write) => new()
    {
        Label = label, Tip = tip,
        Default = NbTimeDefaultMs, Min = NbTimeMinMs, Max = NbTimeMaxMs, Step = 0.01, Format = "0.00", Unit = " ms",
        Read = n => read(n) ?? NbTimeDefaultMs, Write = (n, v) => write(n, Math.Round(v, 2)),
    };

    private static NoiseParam NbAverage(Func<NrConfig, double?> read, Func<NrConfig, double, NrConfig> write) => new()
    {
        Label = "Averaging", Default = 50, Min = 10, Max = 500, Step = 10, Unit = " ms",
        Tip = "How long the blanker averages the signal to find the level the threshold is measured from. "
              + "Shorter follows fading faster; longer is steadier when pulses come close together.",
        Read = n => read(n) ?? 50, Write = (n, v) => write(n, Math.Round(v)),
    };

    private const string NbLeadTip =
        "How long before each detected pulse the blanking starts. Raise it if a click still gets through at the front of each pulse.";
    private const string NbHangTip =
        "How long the blanking goes on after each pulse. Raise it for wider pulses or ones that ring; "
        + "the more is blanked, the more of the signal goes with it.";
    private const string NbSlewTip =
        "How quickly the signal fades into and out of each blanked gap. Longer is smoother and makes the blanked stretch longer.";

    private NoisePanel NoisePanelFor(Blanker mode) => mode switch
    {
        Blanker.Nb1 => Panel(new NoisePanel("NB1 (blanker)",
            "NB1 cuts each pulse out and leaves silence in the gap. These are NB1's own settings; "
            + "choose NB2 to see its settings. Rest the pointer on a setting for what it does.",
            NbThresholdRow,
            NbTime("Lead", NbLeadTip, n => n.Nb1LeadMs, (n, v) => n with { Nb1LeadMs = v }),
            NbTime("Hang", NbHangTip, n => n.Nb1HangMs, (n, v) => n with { Nb1HangMs = v }),
            NbTime("Slew", NbSlewTip, n => n.Nb1SlewMs, (n, v) => n with { Nb1SlewMs = v }),
            NbAverage(n => n.Nb1BackTauMs, (n, v) => n with { Nb1BackTauMs = v }))),
        Blanker.Nb2 => Panel(new NoisePanel("NB2 (blanker with fill)",
            "NB2 cuts each pulse out and can fill the gap. These are NB2's own settings; "
            + "choose NB1 to see its settings. Rest the pointer on a setting for what it does.",
            NbThresholdRow,
            new NoiseParam
            {
                Label = "Fill gap with", Default = 0,
                Options = ["Silence", "Sample before", "Average of both sides", "Sample after", "Interpolation"],
                Tip = "What NB2 puts where a pulse was. Silence leaves a hole, as NB1 does. Sample before and "
                      + "Sample after hold the last good value from that side. Average of both sides holds the "
                      + "mean of the two. Interpolation draws a line from one side to the other, usually the least audible.",
                Read = n => n.Nb2Mode ?? 0, Write = (n, v) => n with { Nb2Mode = (int)v },
            },
            NbTime("Lead", NbLeadTip, n => n.Nb2LeadMs, (n, v) => n with { Nb2LeadMs = v }),
            NbTime("Hang", NbHangTip, n => n.Nb2HangMs, (n, v) => n with { Nb2HangMs = v }),
            NbTime("Slew", NbSlewTip, n => n.Nb2SlewMs, (n, v) => n with { Nb2SlewMs = v }),
            NbAverage(n => n.Nb2BackTauMs, (n, v) => n with { Nb2BackTauMs = v }))),
        Blanker.Snb => Panel(new NoisePanel("SNB (spectral blanker)",
            "SNB works on the receive audio inside the passband. It finds clicks the signal around them "
            + "doesn't predict and rebuilds those samples from that signal. Rest the pointer on a setting for what it does.",
            new NoiseParam
            {
                Label = "Threshold", Default = 20, Min = 4, Max = 60,
                Tip = "How far above the background a click must stand to be blanked (WDSP's k2). "
                      + "Lower blanks more; too low starts to rebuild parts of the signal itself.",
                Read = n => n.SnbK2 ?? 20, Write = (n, v) => n with { SnbK2 = Math.Round(v) },
            },
            new NoiseParam
            {
                Label = "Background", Default = 8, Min = 2, Max = 30, Step = 0.5, Format = "0.0",
                Tip = "How strong a sample may be and still count toward the background level the threshold "
                      + "is measured from, as a multiple of the median (WDSP's k1). Lower keeps clicks out of the "
                      + "background, so more are caught in heavy noise.",
                Read = n => n.SnbK1 ?? 8, Write = (n, v) => n with { SnbK1 = Math.Round(v, 1) },
            },
            SnbSamples("Lead", 2, 12, NbLeadTip, n => n.SnbPreSamples, (n, v) => n with { SnbPreSamples = v }),
            SnbSamples("Hang", 2, 12, NbHangTip, n => n.SnbPostSamples, (n, v) => n with { SnbPostSamples = v }),
            SnbSamples("Bridge", 10, 24,
                "Clicks closer together than this are blanked as one, gap included. "
                + "Longer suits bursts of clicks; shorter keeps more of the signal between them.",
                n => n.SnbBridgeSamples, (n, v) => n with { SnbBridgeSamples = v }))),
        _ => Panel(new NoisePanel("", "")),
    };

    /// <summary>An SNB time: whole samples at SNB's 12 kHz rate, shown in ms.</summary>
    private static NoiseParam SnbSamples(string label, int def, int max, string tip,
        Func<NrConfig, int?> read, Func<NrConfig, int, NrConfig> write) => new()
    {
        Label = label, Tip = tip, Default = def, Max = max, Scale = 1 / 12.0, Format = "0.00", Unit = " ms",
        Read = n => read(n) ?? def, Write = (n, v) => write(n, (int)Math.Round(v)),
    };

    private NoisePanel NoisePanelFor(NrMode mode) => mode switch
    {
        NrMode.Anr => Panel(new NoisePanel("NR1 (LMS)", "NR1 has no adjustable settings in the engine.")),
        NrMode.Rnnr => Panel(new NoisePanel("NR3 (RNNoise)", "NR3 has no adjustable settings; it only needs a model file.")),
        NrMode.Emnr => Panel(new NoisePanel("NR2 (spectral)", "",
            new NoiseParam
            {
                Label = "Gain method", Default = 2, Options = ["Linear", "Log", "Gamma", "Trained"],
                Read = n => n.EmnrGainMethod ?? 2, Write = (n, v) => n with { EmnrGainMethod = (int)v },
            },
            new NoiseParam
            {
                Label = "Noise estimate", Default = 0, Options = ["OSMS", "MMSE", "NSTAT"],
                Read = n => n.EmnrNpeMethod ?? 0, Write = (n, v) => n with { EmnrNpeMethod = (int)v },
            },
            new NoiseParam
            {
                Label = "Artifact filter", Default = 1, IsToggle = true,
                Read = n => n.EmnrAeRun ?? true ? 1 : 0, Write = (n, v) => n with { EmnrAeRun = v != 0 },
            },
            new NoiseParam
            {
                Label = "Trained T1", Default = -0.5, Min = -5, Max = 5, Step = 0.1, Format = "0.0",
                Read = n => n.EmnrTrainT1 ?? -0.5, Write = (n, v) => n with { EmnrTrainT1 = Math.Round(v, 1) },
            },
            new NoiseParam
            {
                Label = "Trained T2", Default = 0.2, Min = 0.02, Max = 0.3, Step = 0.01, Format = "0.00",
                Read = n => n.EmnrTrainT2 ?? 0.2, Write = (n, v) => n with { EmnrTrainT2 = Math.Round(v, 2) },
            },
            new NoiseParam
            {
                Label = "Comfort noise", Default = 1, IsToggle = true,
                Read = n => n.EmnrPost2Run ?? true ? 1 : 0, Write = (n, v) => n with { EmnrPost2Run = v != 0 },
            },
            new NoiseParam
            {
                Label = "Factor", Default = 15,
                Read = n => n.EmnrPost2Factor ?? 15, Write = (n, v) => n with { EmnrPost2Factor = v },
            },
            new NoiseParam
            {
                Label = "Level", Default = 15,
                Read = n => n.EmnrPost2Nlevel ?? 15, Write = (n, v) => n with { EmnrPost2Nlevel = v },
            },
            new NoiseParam
            {
                Label = "Rate", Default = 5, Max = 30, Unit = " s",
                Read = n => n.EmnrPost2Rate ?? 5, Write = (n, v) => n with { EmnrPost2Rate = v },
            },
            new NoiseParam
            {
                Label = "Taper", Default = 12, Unit = " bins",
                Read = n => n.EmnrPost2Taper ?? 12, Write = (n, v) => n with { EmnrPost2Taper = (int)v },
            })),
        NrMode.Sbnr => Panel(new NoisePanel("NR4 (libspecbleach)", "",
            new NoiseParam
            {
                Label = "Reduction", Default = 10, Max = 20, Unit = " dB",
                Read = n => n.Nr4ReductionAmount ?? 10, Write = (n, v) => n with { Nr4ReductionAmount = v },
            },
            new NoiseParam
            {
                Label = "Smoothing", Default = 0, Unit = " %",
                Read = n => n.Nr4SmoothingFactor ?? 0, Write = (n, v) => n with { Nr4SmoothingFactor = v },
            },
            new NoiseParam
            {
                Label = "Whitening", Default = 0, Unit = " %",
                Read = n => n.Nr4WhiteningFactor ?? 0, Write = (n, v) => n with { Nr4WhiteningFactor = v },
            },
            new NoiseParam
            {
                Label = "Noise rescale", Default = 2, Max = 12, Unit = " dB",
                Read = n => n.Nr4NoiseRescale ?? 2, Write = (n, v) => n with { Nr4NoiseRescale = v },
            },
            new NoiseParam
            {
                Label = "Post-filter", Default = -10, Min = -10, Max = 10, Unit = " dB",
                Read = n => n.Nr4PostFilterThreshold ?? -10, Write = (n, v) => n with { Nr4PostFilterThreshold = v },
            },
            new NoiseParam
            {
                Label = "Noise scaling", Default = 0, Options = ["Method 1", "Method 2", "Method 3"],
                Read = n => n.Nr4NoiseScalingType ?? 0, Write = (n, v) => n with { Nr4NoiseScalingType = (int)v },
            })),
        NrMode.Nnr => Panel(new NoisePanel("NNR (neural)", "",
            new NoiseParam
            {
                Label = "Model", Default = 0, Options = ["Standard", "Premium"],
                Read = n => n.NnrModel ?? 0, Write = (n, v) => n with { NnrModel = (int)v },
            },
            new NoiseParam
            {
                Label = "Mask floor", Default = -25, Min = -60, Max = 0, Unit = " dB",
                Read = n => n.NnrMaskFloorDb ?? -25, Write = (n, v) => n with { NnrMaskFloorDb = v },
            },
            new NoiseParam
            {
                Label = "Alpha", Default = 1, Max = 4, Step = 0.1, Format = "0.0",
                Read = n => n.NnrAlpha ?? 1, Write = (n, v) => n with { NnrAlpha = Math.Round(v, 1) },
            },
            new NoiseParam
            {
                Label = "Knee", Default = 10, Max = 40, Unit = " dB",
                Read = n => n.NnrKneeDb ?? 10, Write = (n, v) => n with { NnrKneeDb = v },
            },
            new NoiseParam
            {
                Label = "Tau", Default = 2, Min = 0.05, Max = 30, Step = 0.05, Format = "0.00", Unit = " s",
                Read = n => n.NnrTauSeconds ?? 2, Write = (n, v) => n with { NnrTauSeconds = Math.Round(v, 2) },
            },
            new NoiseParam
            {
                Label = "Max gain", Default = 12, Max = 24, Unit = " dB",
                Read = n => n.NnrMaxGainDb ?? 12, Write = (n, v) => n with { NnrMaxGainDb = v },
            },
            new NoiseParam
            {
                Label = "Attack", Default = 0, Max = 500, Unit = " ms",
                Read = n => n.NnrAttackMs ?? 0, Write = (n, v) => n with { NnrAttackMs = v },
            },
            new NoiseParam
            {
                Label = "Release", Default = 0, Max = 500, Unit = " ms",
                Read = n => n.NnrReleaseMs ?? 0, Write = (n, v) => n with { NnrReleaseMs = v },
            })),
        _ => Panel(new NoisePanel("", "")),
    };

    private NoisePanel Panel(NoisePanel panel)
    {
        _noisePanels = [.. _noisePanels, panel];
        foreach (var row in panel.Rows)
        {
            row.Changed = () =>
            {
                // The receiver the change was made for, not whichever is active when it goes.
                _noiseSender ??= new Latest<int>(rx => SendNoiseParamsAsync(rx));
                _noiseSender.Send(ActiveRx);
            };
        }
        return panel;
    }

    /// <summary>Another receiver is active, or the connection ended: the
    /// settings touched so far belong to the last one.</summary>
    private void ForgetNoiseEdits()
    {
        foreach (var row in _noisePanels.SelectMany(p => p.Rows)) row.Forget();
    }

    /// <summary>A popup is opening: show what the engine has for the active receiver.</summary>
    public async Task LoadNoisePanelAsync(NoisePanel panel)
    {
        if (!IsConnected) return;
        await Try(async () =>
        {
            var s = await _client!.GetStateAsync();
            var nr = RxSettingsOf(s, ActiveRx).Nr ?? new NrConfig();
            foreach (var row in panel.Rows) row.Load(nr);
        });
    }

    private async Task SendNoiseParamsAsync(int rx)
    {
        if (!IsConnected) return;
        var s = await _client!.GetStateAsync();
        // Switched receivers meanwhile: the touched marks are the new one's now.
        if (rx != ActiveRx) return;
        var nr = RxSettingsOf(s, rx).Nr ?? new NrConfig();
        foreach (var row in _noisePanels.SelectMany(p => p.Rows).Where(r => r.Touched))
            nr = row.Write(nr, row.Value);
        await SendNrAsync(nr, rx);
    }

    /// <summary>Light the NB/NR buttons and ANF from a receiver's noise block
    /// (connect, the 1 s poll and a receiver switch).</summary>
    private void UpdateNoise(RxSettings view)
    {
        var nr = view.Nr;
        Mark(NoiseBlankers, BlankerOf(nr));
        Mark(NoiseReductions, nr?.NrMode ?? NrMode.Off);
        AnfOn = nr?.AnfEnabled ?? false;
        ApfOn = nr?.ApfEnabled ?? false;
    }

    /// <summary>Remember a noise-block change this side just sent, so the
    /// panadapter chips show it before the next poll.</summary>
    private void NoteNrSent(int rx, NrConfig nr)
    {
        int i = Math.Clamp(rx, 0, MaxSlices - 1);
        if (_slices[i] is { } r) _slices[i] = r with { Nr = nr, NrMode = nr.NrMode };
        OnPropertyChanged(RxReadouts);
    }

    /// <summary>The active receiver's whole noise block: the flat endpoint
    /// for RX1, receiver ActiveRx's own for slices 1..3 (or rx's, when given).</summary>
    private async Task SendNrAsync(NrConfig nr, int? forRx = null)
    {
        int rx = forRx ?? ActiveRx;
        if (rx == 0) await _client!.SetNrAsync(nr);
        else await _client!.SetReceiverAsync(rx, new ReceiverSetRequest(NrMode: nr.NrMode, Nr: nr));
        NoteNrSent(rx, nr);
    }
}
