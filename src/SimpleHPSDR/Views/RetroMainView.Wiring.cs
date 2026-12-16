using Avalonia.Threading;
using SimpleHPSDR.Contracts;
using SimpleHPSDR.Controls.Retro;
using SimpleHPSDR.ViewModels;

namespace SimpleHPSDR.Views;

/// <summary>
/// The retro panel's receive side (the transmit side is in
/// RetroMainView.Transmit.cs), wired to the view model (step 4 of the
/// retro view plan). Each key and knob calls what the other layouts already
/// call; <see cref="Refresh"/> puts the view model's state back on the panel,
/// so a change made in Config, by CAT or in another window turns the knobs and
/// lights the keys. The knobs raise <see cref="RetroKnob.Turned"/> only when
/// the operator turns them, never when Refresh moves them, so the two can't
/// chase each other.
///
/// A is slice A1; B is <see cref="MainViewModel.SecondSlice"/> (A2, or B1 with
/// one slice per panadapter). The main display shows the active slice and the
/// SUB row the other of the two.
/// </summary>
public partial class RetroMainView
{
    private const long ChannelStepHz = 10_000, MhzStepHz = 1_000_000, TwentyNineMhzHz = 29_000_000;
    private const int MinFilterWidthHz = 100;
    private const int StatusChars = 64;
    private static readonly TimeSpan PowerHold = TimeSpan.FromSeconds(1);

    // Band keys 1 to 9 and 0, as printed on them (1.8, 3.5, 7 ... 28, 29).
    // 60 m and 6 m have no key: direct entry reaches them.
    private static readonly string[] BandKeyBands = ["160", "80", "40", "30", "20", "17", "15", "12", "10"];

    private bool _knobsSet;
    private bool _refreshQueued;
    private bool _fine;            // FINE: the main knob moves 1 Hz a click
    private bool _memMode;         // RX M.CH: the channel knob recalls the stored memories in turn
    private bool _memScroll;       // MEMORY M.IN once: the channel knob picks the memory to store in
    private int _memIndex;         // the memory selected, 0 to 47 (A1 to C16)
    private int _stackIndex = -1;  // QUICK MEMO MR: the band stack entry recalled last
    private int _nbLoadedRx = -1;  // the slice the NB LEVEL threshold was read from
    private DispatcherTimer? _powerHold;
    private bool _powerHeld;

    private void WirePanel()
    {
        // ---- power and display ----
        PowerKey.Pressed += (_, _) => StartPowerHold();
        PowerKey.Released += (_, _) => _powerHold?.Stop();
        PowerKey.Click += (_, _) => OnPowerClick();
        DimKey.Click += (_, _) => ToggleDim();

        // ---- tuning ----
        MainDial.Turned += (_, c) => Do(vm =>
        {
            if (vm.EditingFrequency) vm.CancelFrequencyEntry();
            if (_fine) vm.TuneTo(vm.VfoHz + c);
            else vm.TuneBySteps(c);
        });
        FineKey.Click += (_, _) => { _fine = !_fine; QueueRefresh(); };
        FLockKey.Click += (_, _) => Do(vm => vm.ToggleVfoLockCommand.Execute(null));
        MhzUpKey.Click += (_, _) => Do(vm => vm.TuneTo(vm.VfoHz + MhzStepHz));
        MhzDownKey.Click += (_, _) => Do(vm => vm.TuneTo(vm.VfoHz - MhzStepHz));
        ChannelKnob.Turned += (_, c) => Do(vm => OnChannelKnob(vm, c));

        // ---- band keys, direct entry ----
        RetroButton[] bandKeys = [Band1Key, Band2Key, Band3Key, Band4Key, Band5Key, Band6Key, Band7Key, Band8Key, Band9Key, Band0Key];
        for (int i = 0; i < bandKeys.Length; i++)
        {
            int key = i;
            bandKeys[i].Click += (_, _) => Do(vm => OnBandKey(vm, key));
        }
        EntKey.Click += (_, _) => Do(vm =>
        {
            if (vm.EditingFrequency) vm.EnterFrequencyCommand.Execute(null);
            else
            {
                vm.BeginFrequencyEntry();
                vm.Status = "Key in the frequency (MHz below 100, kHz above), then ENT. CLR cancels.";
            }
        });
        ClrKey.Click += (_, _) => Do(vm =>
        {
            if (vm.EditingFrequency) vm.CancelFrequencyEntry();
            else if (_memScroll) { _memScroll = false; vm.Status = "Memory store cancelled."; }
        });

        // ---- modes: a second press gives the other sideband, or SAM ----
        LsbKey.Click += (_, _) => Do(vm => SelectMode(vm, RxMode.LSB));
        UsbKey.Click += (_, _) => Do(vm => SelectMode(vm, RxMode.USB));
        CwKey.Click += (_, _) => Do(vm => SelectMode(vm, vm.Mode == RxMode.CWU ? RxMode.CWL : RxMode.CWU));
        FskKey.Click += (_, _) => Do(vm => SelectMode(vm, vm.Mode == RxMode.DIGU ? RxMode.DIGL : RxMode.DIGU));
        AmKey.Click += (_, _) => Do(vm => SelectMode(vm, vm.Mode == RxMode.AM ? RxMode.SAM : RxMode.AM));
        FmKey.Click += (_, _) => Do(vm => SelectMode(vm, RxMode.FM));

        // ---- slices ----
        RxAKey.Click += (_, _) => Do(vm => { _memMode = false; _ = vm.MakeActiveAsync(0); });
        RxBKey.Click += (_, _) => Do(vm =>
        {
            _memMode = false;
            int b = MainViewModel.SecondSlice;
            _ = vm.SliceOn(b) ? vm.MakeActiveAsync(b) : vm.AddSliceAsync(b, vm.VfoHz);
        });
        RxMKey.Click += (_, _) => Do(ToggleMemoryMode);
        TxAKey.Click += (_, _) => Do(vm => _ = vm.TransmitOnAsync(0));
        TxBKey.Click += (_, _) => Do(vm => _ = TransmitOnBAsync(vm));
        SubKey.Click += (_, _) => Do(vm => _ = ToggleSubAsync(vm));
        ABKey.Click += (_, _) => Do(vm =>
        {
            int sub = SubSlice(vm);
            _ = vm.CopySliceToAsync(vm.ActiveRx, sub);
        });
        SwapKey.Click += (_, _) => Do(vm =>
        {
            if (vm.CanSwapSlices) vm.SwapSlicesCommand.Execute(null);
            else vm.Status = "RX↔SUB needs the SUB receiver on.";
        });
        SubTuneKnob.Turned += (_, c) => Do(vm =>
        {
            int sub = SubSlice(vm);
            if (sub != vm.ActiveRx && vm.SliceOn(sub)) _ = vm.TuneSliceByStepsAsync(sub, c);
            else vm.Status = "The SUB receiver is off: the SUB key turns it on.";
        });

        // ---- RIT and XIT ----
        RitKey.Click += (_, _) => Do(vm => vm.ToggleRitCommand.Execute(null));
        XitKey.Click += (_, _) => Do(vm => vm.ToggleXitCommand.Execute(null));
        ClearKey.Click += (_, _) => Do(vm => { vm.ClearRit(); vm.ClearXit(); });
        RitKnob.Turned += (_, c) => Do(vm =>
        {
            if (vm.RitOn) vm.NudgeRit(c);
            if (vm.XitOn) vm.NudgeXit(c);
            if (!vm.RitOn && !vm.XitOn) vm.Status = "Turn RIT or XIT on first.";
        });

        // ---- audio and gain ----
        AfKnob.Turned += (_, _) => Do(vm => vm.AfGainDb = AfKnob.Value);
        SubAfKnob.Turned += (_, _) => Do(vm =>
        {
            int sub = SubSlice(vm);
            if (sub != vm.ActiveRx && vm.SliceOn(sub)) vm.NudgeSliceAfDb(sub, SubAfKnob.Value - vm.SliceAfDb(sub));
        });
        RfKnob.Turned += (_, _) => Do(vm => vm.AgcTopDb = RfKnob.Value);
        SqlKnob.Turned += (_, _) => Do(vm =>
        {
            // Fully anticlockwise is squelch off, as on the radio.
            vm.SquelchLevel = SqlKnob.Value;
            if (vm.SquelchOn != SqlKnob.Value > 0) vm.ToggleSquelchCommand.Execute(null);
        });
        PitchKnob.Turned += (_, _) => Do(vm => vm.CwSidetoneHz = (int)Math.Round(PitchKnob.Value));
        KeySpeedKnob.Turned += (_, _) => Do(vm => vm.CwWpm = (int)Math.Round(KeySpeedKnob.Value));
        AgcSwitch.Turned += (_, _) => Do(vm => SetAgc(vm, AgcSwitch.SelectedIndex));
        NotchKey.Click += (_, _) => Do(vm => vm.ToggleAnfCommand.Execute(null));
        // THRU/AUTO is diversity: the nearest key to an antenna switch on this panel.
        ThruAutoKey.Click += (_, _) => Do(vm =>
        {
            if (vm.HasDiversity) vm.Diversity.On = !vm.Diversity.On;
            else vm.Status = "Diversity needs a radio with two receive inputs (ANAN-7000DLE, 8000DLE, G2 and similar).";
        });
        ThruAutoKey.ContextRequested += (_, e) =>
        {
            (Avalonia.Controls.TopLevel.GetTopLevel(this) as MainWindow)?.OpenDiversity();
            e.Handled = true;
        };

        // ---- noise blanker, attenuator, preamp ----
        Nb1Key.Click += (_, _) => Do(vm => ToggleNb(vm, Blanker.Nb1, "NB1"));
        Nb2Key.Click += (_, _) => Do(vm => ToggleNb(vm, Blanker.Nb2, "NB2"));
        NbLevelKnob.Turned += (_, _) => Do(vm =>
        {
            // Clockwise blanks more: a lower threshold.
            if (NbThreshold(vm) is { } p) p.Value = p.Max - NbLevelKnob.Value;
        });
        AttSwitch.Turned += (_, _) => Do(vm =>
        {
            // A USB receiver has no attenuator: the four positions set its LNA step, from the most gain to the least.
            if (vm.IsUsbRadio)
            {
                vm.UsbAutoLna = false;
                vm.UsbLnaStep = Math.Round(vm.UsbLnaMax * AttSwitch.SelectedIndex / 3.0);
                vm.Status = $"LNA {vm.UsbLnaText}";
                return;
            }
            int db = AttSwitch.SelectedIndex * 6;
            if (db > 0 && vm.PreampOn && !vm.AttOnRx2Jack) vm.PreampOn = false;
            vm.AttenDb = db;
        });
        AipKey.Click += (_, _) => Do(vm =>
        {
            // AIP on is the preamp out of the way; this app has preamp or attenuator, not both.
            if (vm.AttOnRx2Jack) { vm.Status = "The RX2 input has no preamp."; return; }
            if (vm.PreampOn) vm.PreampOn = false;
            else
            {
                vm.AttenDb = 0;
                vm.PreampOn = true;
            }
        });

        // ---- filter ----
        HighCutKnob.Turned += (_, _) => Do(vm => SetHighCut(vm, (int)HighCutKnob.Value));
        LowCutKnob.Turned += (_, _) => Do(vm => SetLowCut(vm, (int)LowCutKnob.Value));
        IfVbtKnob.Turned += (_, _) => Do(vm => SetWidth(vm, (int)IfVbtKnob.Value));
        Filter883Key.Click += (_, _) => Do(vm => vm.StepFilterPreset(-1));   // wider
        Filter455Key.Click += (_, _) => Do(vm => vm.StepFilterPreset(+1));   // narrower

        // ---- memories ----
        MemInKey.Click += (_, _) => Do(OnMemoryIn);
        MemToVfoKey.Click += (_, _) => Do(OnMemoryToVfo);
        QuickInKey.Click += (_, _) => Do(vm => { _stackIndex = -1; _ = vm.SaveToBandStackAsync(); });
        QuickRecallKey.Click += (_, _) => Do(vm => _ = RecallQuickMemoAsync(vm));

        WireTransmit();
    }

    // The knobs' ranges are the view model's. Set once a view model is here,
    // so the panel alone (tools/retro-shots) keeps the mockup's positions.
    private void SetKnobRanges()
    {
        if (_knobsSet) return;
        _knobsSet = true;
        static void Range(RetroKnob k, double min, double max, double step)
        {
            k.Minimum = min;
            k.Maximum = max;
            k.Step = step;
        }
        Range(AfKnob, -50, 20, 1);
        Range(SubAfKnob, -40, 20, 1);
        Range(RfKnob, 30, 120, 2);
        Range(SqlKnob, 0, 100, 2);
        Range(PitchKnob, 200, 1200, 10);
        Range(KeySpeedKnob, 5, 50, 1);
        Range(NbLevelKnob, 0, 100, 2);
        Range(HighCutKnob, 0, 10_000, 50);
        Range(LowCutKnob, 0, 1000, 25);
        Range(IfVbtKnob, MinFilterWidthHz, 12_000, 100);
        SetTransmitKnobRanges();
    }

    /// <summary>Run a key's or knob's action when connected, then show the result.</summary>
    private void Do(Action<MainViewModel> action)
    {
        if (_wired is not { } vm) return;
        if (vm.IsConnected) action(vm);
        else vm.Status = "Not connected: press POWER to choose a radio.";
        QueueRefresh();
    }

    // ---- refresh from the view model -----------------------------------

    private void QueueRefresh()
    {
        if (_refreshQueued) return;
        _refreshQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _refreshQueued = false;
            Refresh();
        });
    }

    private void Refresh()
    {
        if (_wired is not { } vm) return;
        bool on = vm.IsConnected;
        int b = MainViewModel.SecondSlice, sub = SubSlice(vm), active = vm.ActiveRx;
        var mode = vm.Mode;
        bool subOn = sub != active && vm.SliceOn(sub);
        if (!on) { _memMode = _memScroll = false; _nbLoadedRx = -1; }

        // The display.
        Display.PowerOn = on;
        Display.Dim = DimKey.Lit = vm.AppSettings.RetroDim;
        Display.MainHz = vm.VfoHz;
        Display.EntryText = vm.EditingFrequency ? vm.FrequencyEntry : null;
        Display.OffsetHz = (int)(vm.RitOn ? vm.RitHz : vm.XitOn ? vm.XitHz : 0);
        Display.TxHz = vm.RxHz(vm.TxRx) + (vm.XitOn ? vm.XitHz : 0);
        Display.SubOn = subOn;
        Display.SubHz = subOn ? vm.RxHz(sub) : 0;
        Display.RxVfo = _memMode ? "M" : active == 0 ? "A" : active == b ? "B" : null;
        Display.Split = vm.SliceCount > 1 && vm.TxRx != active;
        Display.FLock = FLockKey.Lit = vm.VfoLocked;
        Display.Data = mode is RxMode.DIGU or RxMode.DIGL;
        Display.Rit = RitKey.Lit = vm.RitOn;
        Display.Xit = XitKey.Lit = vm.XitOn;
        Display.Fine = FineKey.Lit = _fine;
        Display.MCh = RxMKey.Lit = _memMode;
        Display.MScr = _memScroll;
        Display.Filter1Text = vm.FilterText;
        Display.Filter2Text = vm.FilterSlotName is { Length: > 0 } slot ? slot : "VAR";
        Display.TopMeter = on ? VfdDisplay.SegmentsForDbm(vm.SignalDbm) : 0;
        Display.SubMeter = 0;   // the engine's signal reading is the active slice's only
        StatusText.Text = Shorten(vm.Status);

        // The keys' lamps.
        LsbKey.Lit = mode == RxMode.LSB;
        UsbKey.Lit = mode == RxMode.USB;
        CwKey.Lit = mode is RxMode.CWU or RxMode.CWL;
        FskKey.Lit = mode is RxMode.DIGU or RxMode.DIGL;
        AmKey.Lit = mode is RxMode.AM or RxMode.SAM;
        FmKey.Lit = mode == RxMode.FM;
        RxAKey.Lit = on && !_memMode && active == 0;
        RxBKey.Lit = on && !_memMode && active == b;
        TxAKey.Lit = on && vm.TxRx == 0;
        TxBKey.Lit = on && vm.TxRx == b;
        SubKey.Lit = SubLamp.Lit = on && vm.SliceOn(b);
        NotchKey.Lit = vm.AnfOn;
        NotchKey.LedColor = vm.AnfBypassed ? RetroPaint.LedDim : RetroPaint.LedGreen;
        ThruAutoKey.Lit = on && vm.HasDiversity && vm.Diversity.On;
        Nb1Key.Lit = vm.NbLabel == "NB1";
        Nb2Key.Lit = vm.NbLabel == "NB2";
        Nb1Key.LedColor = Nb2Key.LedColor = vm.NbBypassed ? RetroPaint.LedDim : RetroPaint.LedGreen;
        AipKey.Lit = AipLamp.Lit = on && !(vm.PreampOn && !vm.AttOnRx2Jack);

        // The knobs and switches.
        AfKnob.Value = vm.AfGainDb;
        SubAfKnob.Value = subOn ? vm.SliceAfDb(sub) : 0;
        RfKnob.Value = vm.AgcTopDb;
        SqlKnob.Value = vm.SquelchOn ? vm.SquelchLevel : 0;
        PitchKnob.Value = vm.CwSidetoneHz;
        KeySpeedKnob.Value = vm.CwWpm;
        AgcSwitch.SelectedIndex = vm.AgcAuto ? 1 : vm.AgcSpeedLabel switch { "Off" => 0, "Fast" => 2, "Med" => 3, _ => 4 };
        AttSwitch.SelectedIndex = vm.IsUsbRadio
            ? Math.Clamp((int)Math.Round(3 * vm.UsbLnaStep / Math.Max(1, vm.UsbLnaMax)), 0, 3)
            : Math.Clamp((int)Math.Round(vm.AttenDb / 6), 0, 3);
        if (on && _nbLoadedRx != active)
        {
            _nbLoadedRx = active;
            _ = vm.LoadNoisePanelAsync(vm.NbParams);
        }
        if (NbThreshold(vm) is { } p) NbLevelKnob.Value = p.Max - p.Value;
        var (lowCut, highCut) = AudioEdges(vm.FilterLowHz, vm.FilterHighHz);
        LowCutKnob.Value = lowCut;
        HighCutKnob.Value = highCut;
        IfVbtKnob.Value = Math.Abs(vm.FilterHighHz - vm.FilterLowHz);

        RefreshTransmit(vm, on);
    }

    private static string Shorten(string status) =>
        status.Length <= StatusChars ? status : status[..(StatusChars - 1)].TrimEnd() + "…";

    // ---- power and DIM -------------------------------------------------

    // POWER: not connected, a press chooses a radio. Connected, it has to be
    // held for a second, since choosing a radio disconnects this one.
    private void StartPowerHold()
    {
        _powerHeld = false;
        if (_wired is not { IsConnected: true }) return;
        _powerHold ??= new DispatcherTimer { Interval = PowerHold };
        _powerHold.Tick -= OnPowerHeld;
        _powerHold.Tick += OnPowerHeld;
        _powerHold.Start();
    }

    private void OnPowerHeld(object? sender, EventArgs e)
    {
        _powerHold?.Stop();
        _powerHeld = true;
        _wired?.ChooseRadioCommand.Execute(null);
    }

    private void OnPowerClick()
    {
        if (_powerHeld) { _powerHeld = false; return; }
        if (_wired is not { } vm) return;
        if (!vm.IsConnected) vm.ChooseRadioCommand.Execute(null);
        else vm.Status = "Hold POWER for a second to choose another radio (this one disconnects).";
    }

    private void ToggleDim()
    {
        if (_wired is not { } vm)
        {
            Display.Dim = DimKey.Lit = !Display.Dim;
            return;
        }
        vm.AppSettings.RetroDim = !vm.AppSettings.RetroDim;
        vm.AppSettings.Save();
        QueueRefresh();
    }

    // ---- tuning, bands and modes ---------------------------------------

    // M.CH/VFO.CH: 10 kHz steps on the VFO; in M.CH the stored memories in
    // turn; after MEMORY M.IN, every memory, to choose where to store.
    private void OnChannelKnob(MainViewModel vm, int clicks)
    {
        int count = vm.Memories.Count;
        if (_memScroll)
        {
            _memIndex = ((_memIndex + clicks) % count + count) % count;
            ShowMemory(vm, "M.IN stores here, CLR cancels.");
        }
        else if (_memMode)
        {
            if (NextStored(vm, _memIndex, Math.Sign(clicks)) is { } next)
            {
                _memIndex = next;
                _ = vm.Memories[next].Recall.ExecuteAsync(null);
            }
        }
        else
        {
            long hz = vm.VfoHz, floor = hz - hz % ChannelStepHz;
            vm.TuneTo(floor == hz ? hz + clicks * ChannelStepHz
                : clicks > 0 ? floor + clicks * ChannelStepHz
                : floor + (clicks + 1) * ChannelStepHz);
        }
    }

    private void OnBandKey(MainViewModel vm, int key)
    {
        if (vm.EditingFrequency)
        {
            // During direct entry the band keys are the digits.
            if (vm.FrequencyEntry.Length < 9) vm.FrequencyEntry += ((key + 1) % 10).ToString();
            return;
        }
        if (key >= BandKeyBands.Length)
        {
            vm.TuneTo(TwentyNineMhzHz);   // key 0: 29 MHz, the top of 10 m
            return;
        }
        string name = BandKeyBands[key];
        vm.Bands.FirstOrDefault(c => c.Value is Band band && band.Name == name)?.Select.Execute(null);
    }

    private static void SelectMode(MainViewModel vm, RxMode mode) =>
        vm.Modes.FirstOrDefault(c => c.Value is RxMode m && m == mode)?.Select.Execute(null);

    // ---- slices --------------------------------------------------------

    /// <summary>The slice on the SUB row: B, or A while B is the active one.</summary>
    private static int SubSlice(MainViewModel vm) =>
        vm.ActiveRx == MainViewModel.SecondSlice ? 0 : MainViewModel.SecondSlice;

    // SUB: the second slice on or off, staying on the slice in use.
    private static async Task ToggleSubAsync(MainViewModel vm)
    {
        int b = MainViewModel.SecondSlice;
        if (vm.SliceOn(b))
        {
            await vm.RemoveSliceAsync(b);
            return;
        }
        int was = vm.ActiveRx;
        await vm.AddSliceAsync(b, vm.VfoHz);
        if (vm.SliceOn(b) && vm.ActiveRx != was) await vm.MakeActiveAsync(was);
    }

    // TX B: transmit on B, turning it on (on this frequency) if needed.
    private static async Task TransmitOnBAsync(MainViewModel vm)
    {
        int b = MainViewModel.SecondSlice;
        if (!vm.SliceOn(b))
        {
            int was = vm.ActiveRx;
            await vm.AddSliceAsync(b, vm.VfoHz);
            if (!vm.SliceOn(b)) return;
            if (vm.ActiveRx != was) await vm.MakeActiveAsync(was);
        }
        await vm.TransmitOnAsync(b);
    }

    // ---- AGC, noise blanker --------------------------------------------

    // The switch: OFF, AUTO, FAST, MID, SLOW. OFF is the fixed gain; SLOW
    // stands for the app's Long as well.
    private static void SetAgc(MainViewModel vm, int index)
    {
        bool auto = index == 1;
        if (vm.AgcAuto != auto) vm.ToggleAgcAutoCommand.Execute(null);
        if (auto) return;
        var speed = index switch { 0 => AgcMode.Fixed, 2 => AgcMode.Fast, 3 => AgcMode.Med, _ => AgcMode.Slow };
        vm.AgcSpeedChoices.FirstOrDefault(c => c.Value is AgcMode m && m == speed)?.Select.Execute(null);
    }

    private static void ToggleNb(MainViewModel vm, Blanker mode, string label)
    {
        var want = vm.NbLabel == label ? Blanker.Off : mode;
        vm.NoiseBlankers.FirstOrDefault(c => c.Value is Blanker m && m == want)?.Select.Execute(null);
    }

    // NB1 and NB2 share one threshold; the knob is that one, whichever
    // blanker's popup is current (SNB's threshold is a different scale).
    private static NoiseParam? NbThreshold(MainViewModel vm) => vm.NbThreshold;

    // ---- filter knobs --------------------------------------------------
    // The engine's edges are offsets from the carrier: both above it on an
    // upper sideband, both below on a lower one, either side on AM and FM.
    // The knobs work in audio terms: the low cut and the high cut.

    private enum Side { Upper, Lower, Both }

    private static Side SideOf(int lo, int hi) => lo >= 0 ? Side.Upper : hi <= 0 ? Side.Lower : Side.Both;

    private static (int Low, int High) AudioEdges(int lo, int hi) => SideOf(lo, hi) switch
    {
        Side.Upper => (lo, hi),
        Side.Lower => (-hi, -lo),
        _ => (0, Math.Max(-lo, hi)),
    };

    private static (int Lo, int Hi) EngineEdges(Side side, int low, int high) => side switch
    {
        Side.Upper => (low, high),
        Side.Lower => (-high, -low),
        _ => (-high, high),
    };

    // SSB SLOPE TUNE HIGH: the high cut.
    private static void SetHighCut(MainViewModel vm, int high)
    {
        var side = SideOf(vm.FilterLowHz, vm.FilterHighHz);
        var (low, _) = AudioEdges(vm.FilterLowHz, vm.FilterHighHz);
        var (lo, hi) = EngineEdges(side, low, Math.Max(high, low + MinFilterWidthHz));
        vm.DragFilter(lo, hi);
    }

    // SSB SLOPE TUNE LOW: the low cut. AM and FM have none.
    private static void SetLowCut(MainViewModel vm, int low)
    {
        var side = SideOf(vm.FilterLowHz, vm.FilterHighHz);
        if (side == Side.Both) return;
        var (_, high) = AudioEdges(vm.FilterLowHz, vm.FilterHighHz);
        var (lo, hi) = EngineEdges(side, Math.Min(low, high - MinFilterWidthHz), high);
        vm.DragFilter(lo, hi);
    }

    // IF VBT: the width, both edges moving towards or away from the middle.
    // A sideband's edges stay on its own side of the carrier.
    private static void SetWidth(MainViewModel vm, int width)
    {
        int lo0 = vm.FilterLowHz, hi0 = vm.FilterHighHz;
        var side = SideOf(lo0, hi0);
        double mid = (lo0 + hi0) / 2.0;
        int lo = (int)Math.Round(mid - width / 2.0), hi = (int)Math.Round(mid + width / 2.0);
        if (side == Side.Upper) lo = Math.Max(lo, 0);
        if (side == Side.Lower) hi = Math.Min(hi, 0);
        if (hi - lo < MinFilterWidthHz) return;
        vm.DragFilter(lo, hi);
    }

    // ---- memories ------------------------------------------------------

    // RX M.CH: work from the stored memories; the channel knob steps through them.
    private void ToggleMemoryMode(MainViewModel vm)
    {
        if (_memMode)
        {
            _memMode = false;
            vm.Status = "VFO.";
            return;
        }
        int? first = vm.Memories[_memIndex].IsEmpty ? NextStored(vm, _memIndex, 1) : _memIndex;
        if (first is not { } i)
        {
            vm.Status = "No memories stored yet: MEMORY M.IN stores one.";
            return;
        }
        _memScroll = false;
        _memMode = true;
        _memIndex = i;
        _ = vm.Memories[i].Recall.ExecuteAsync(null);
    }

    // MEMORY M.IN: the first press picks the memory (with the channel knob),
    // the second stores the frequency and mode there.
    private void OnMemoryIn(MainViewModel vm)
    {
        if (!_memScroll)
        {
            _memScroll = true;
            ShowMemory(vm, "Turn M.CH to choose, M.IN again stores, CLR cancels.");
            return;
        }
        _memScroll = false;
        vm.Memories[_memIndex].Store.Execute(null);
    }

    // M▸VFO: in M.CH, back to the VFO on the memory's frequency; otherwise
    // recall the memory selected.
    private void OnMemoryToVfo(MainViewModel vm)
    {
        if (_memMode)
        {
            _memMode = false;
            vm.Status = "VFO, on the memory's frequency.";
            return;
        }
        var m = vm.Memories[_memIndex];
        if (m.IsEmpty) vm.Status = $"Memory {m.Name} is open.";
        else _ = m.Recall.ExecuteAsync(null);
    }

    private void ShowMemory(MainViewModel vm, string hint)
    {
        var m = vm.Memories[_memIndex];
        vm.Status = m.IsEmpty ? $"Memory {m.Name}: open. {hint}" : $"Memory {m.Name}: {m.Top} MHz {m.Bottom}. {hint}";
    }

    private static int? NextStored(MainViewModel vm, int from, int dir)
    {
        int count = vm.Memories.Count;
        if (dir == 0) dir = 1;
        for (int n = 1; n <= count; n++)
        {
            int i = ((from + dir * n) % count + count) % count;
            if (!vm.Memories[i].IsEmpty) return i;
        }
        return null;
    }

    // QUICK MEMO MR: the band's saved frequencies, newest first, one a press.
    private async Task RecallQuickMemoAsync(MainViewModel vm)
    {
        var stack = await vm.BandStackAsync();
        if (stack.Count == 0)
        {
            vm.Status = "No quick memos on this band: QUICK MEMO M.IN saves one.";
            return;
        }
        _stackIndex = (_stackIndex + 1) % stack.Count;
        await vm.RecallBandStackAsync(stack[_stackIndex]);
    }
}
