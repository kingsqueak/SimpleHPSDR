using Avalonia.Controls;
using SimpleHPSDR.Controls.Retro;
using SimpleHPSDR.ViewModels;

namespace SimpleHPSDR.Views;

/// <summary>
/// The retro panel's transmit side (step 5 of the retro view plan): REC/SEND,
/// AT TUNE, MIC and PWR, the processor, VOX, MONI, FULL/SEMI, VOICE, the
/// transmit meters and the ON AIR lamp. Every key calls what the other
/// layouts' buttons already set; nothing here keys the radio except the
/// operator's own press of SEND, AT TUNE or VOICE.
/// </summary>
public partial class RetroMainView
{
    // The ALC bracket on the display (18 segments) ends where the app starts
    // warning, 10 dB of gain reduction.
    private const double AlcSegmentsPerDb = 18.0 / 10;

    private bool _compLoaded;
    private Window? _activationWindow;

    private void WireTransmit()
    {
        // ---- keying: SEND and AT TUNE each unkey whatever is on the air ----
        SendKey.Click += (_, _) => Do(vm =>
        {
            if (vm.IsTransmitting) Unkey(vm);
            else vm.MoxOn = true;
        });
        AtTuneKey.Click += (_, _) => Do(vm =>
        {
            if (vm.IsTransmitting) Unkey(vm);
            else vm.TunOn = true;
        });
        VoiceKey.Click += (_, _) => Do(vm => vm.FireVoiceKeyer(1));

        // ---- levels ----
        MicKnob.Turned += (_, _) => Do(vm =>
        {
            vm.MicGainDb = Math.Round(MicKnob.Value);
            vm.Status = $"MIC {vm.MicGainDb:0} dB";
        });
        PwrKnob.Turned += (_, _) => Do(vm =>
        {
            // While the tune carrier is on, PWR sets the tune level.
            if (vm.TunOn)
            {
                vm.TunePct = Math.Round(PwrKnob.Value);
                vm.Status = $"Tune power {vm.TuneLine}";
            }
            else
            {
                vm.DrivePct = Math.Round(PwrKnob.Value);
                vm.Status = $"PWR {vm.DriveLine}";
            }
        });

        // ---- speech processor ----
        ProcKey.Click += (_, _) => Do(vm =>
        {
            vm.SetCompressor(!vm.CompressorOn, vm.CompressorGainDb);
            vm.Status = vm.CompressorOn ? $"Processor on, {vm.CompressorGainDb:0.#} dB." : "Processor off.";
        });
        ProcInKnob.Turned += (_, _) => Do(vm =>
        {
            vm.SetCompressor(vm.CompressorOn, ProcInKnob.Value);
            vm.Status = $"PROCESSOR IN {vm.CompressorGainDb:0.#} dB" + (vm.CompressorOn ? "" : " (PROC is off)");
        });

        // ---- VOX, break-in, monitor ----
        VoxKey.Click += (_, _) => Do(vm => vm.VoxOn = !vm.VoxOn);
        VoxGainKnob.Turned += (_, _) => Do(vm =>
        {
            // Clockwise is more sensitive: a lower threshold.
            vm.VoxThresholdDb = -Math.Round(VoxGainKnob.Value);
            vm.Status = $"VOX threshold {vm.VoxThresholdDb:0} dB";
        });
        VoxDelayKnob.Turned += (_, _) => Do(vm =>
        {
            vm.VoxDelayMs = VoxDelayKnob.Value;
            vm.Status = $"VOX delay {vm.VoxDelayMs:0} ms";
        });
        BreakInKey.Click += (_, _) => Do(vm =>
        {
            vm.CwBreakIn = !vm.CwBreakIn;
            vm.Status = vm.CwBreakIn ? "CW break-in on." : "CW break-in off: SEND keys the radio for CW.";
        });
        MoniKey.Click += (_, _) => Do(vm =>
        {
            // On: hear yourself while transmitting. Off: both monitor switches off.
            bool on = vm.MonitorPreview || vm.MonitorOnTransmit;
            vm.SetMonitorModes(false, !on);
            if (!on && vm.VoxOn && !vm.VoxHeadphones)
                vm.Status = "MONI is paused while VOX is on (headphone mode in the VOX settings lets it run).";
        });
        MoniKnob.Turned += (_, _) => Do(vm =>
        {
            vm.MonitorPct = MoniKnob.Value;
            vm.Status = $"Monitor {vm.MonitorPctText}";
        });

        // ---- meter keys: SWR, and again COMP; ALC (this radio has no Ic reading) ----
        MeterSwrKey.Click += (_, _) => SetMeter(MeterKind() == VfdMidMeter.Swr ? VfdMidMeter.Comp : VfdMidMeter.Swr);
        MeterAlcKey.Click += (_, _) =>
        {
            if (MeterKind() == VfdMidMeter.Alc && _wired is { } vm)
                vm.Status = "Ic: the radio gives no PA current reading, so ALC stays.";
            SetMeter(VfdMidMeter.Alc);
        };
    }

    private void SetTransmitKnobRanges()
    {
        static void Range(RetroKnob k, double min, double max, double step)
        {
            k.Minimum = min;
            k.Maximum = max;
            k.Step = step;
        }
        Range(MicKnob, -20, 40, 1);
        Range(PwrKnob, 0, 100, 1);
        Range(ProcInKnob, 0, MainViewModel.CompressorMaxDb, 0.5);
        Range(VoxGainKnob, 0, 60, 1);
        Range(VoxDelayKnob, 100, 2000, 20);
        Range(MoniKnob, 0, 100, 2);
    }

    private static void Unkey(MainViewModel vm)
    {
        if (vm.MoxOn) vm.MoxOn = false;
        if (vm.TunOn) vm.TunOn = false;
    }

    private VfdMidMeter MeterKind() =>
        _wired is { } vm && Enum.TryParse<VfdMidMeter>(vm.AppSettings.RetroMeter, out var k) ? k : Display.MidMeterKind;

    private void SetMeter(VfdMidMeter kind)
    {
        if (_wired is not { } vm)
        {
            Display.MidMeterKind = kind;
            return;
        }
        vm.AppSettings.RetroMeter = kind.ToString();
        vm.AppSettings.Save();
        QueueRefresh();
    }

    // Everything on the panel that only matters with a transmitter: hidden on a receiver
    // (a USB receiver, or the engine running receive only), keys, knobs, lamps and their labels.
    private Control[] TransmitOnly => _transmitOnly ??=
    [
        SendKey, AtTuneKey, ThruAutoKey, VoiceKey, VoxKey, BreakInKey, MoniKey, ProcKey,
        ProcInKnob, ProcOutKnob, MicKnob, PwrKnob, MeterSwrKey, MeterAlcKey,
        CarKnob, MoniKnob, VoxDelayKnob, AntiVoxKnob, VoxGainKnob, TxAKey, TxBKey, TxMKey,
        OnAirLamp, AtTuneLamp,
        TxLabelMan, TxLabelSemi, TxLabelMoniOff, TxLabelProc, TxLabelMicPwr, TxLabelMeter, TxLabelSwr, TxLabelComp, TxLabelAlc, TxLabelIc, TxLabelVox, TxLabelCar, TxLabelMoni, TxLabelDelay, TxLabelAnti, TxLabelGain, TxLabelTx,
    ];
    private Control[]? _transmitOnly;

    private void RefreshTransmit(MainViewModel vm, bool on)
    {
        foreach (var c in TransmitOnly) c.IsVisible = vm.CanTransmit;
        // A USB receiver whose rig link keys the rig: SEND and the ON AIR lamp are all there is to show.
        SendKey.IsVisible = OnAirLamp.IsVisible = vm.MoxAvailable;

        if (!on) _compLoaded = false;
        else if (!_compLoaded)
        {
            _compLoaded = true;
            _ = vm.LoadCompressorAsync();
        }

        // Meters: power on top, the chosen meter in the middle.
        bool tx = on && vm.IsTransmitting;
        var kind = MeterKind();
        Display.Transmitting = tx;
        Display.PowerFullScale = vm.PowerScaleWatts;
        Display.MidMeterKind = kind;
        if (tx) Display.TopMeter = VfdDisplay.SegmentsForWatts(vm.FwdWatts, vm.PowerScaleWatts);
        Display.MidMeter = !tx ? 0 : kind switch
        {
            VfdMidMeter.Alc => Math.Min(VfdDisplay.MeterSegments, vm.TxAlcDb * AlcSegmentsPerDb),
            VfdMidMeter.Comp => Math.Min(VfdDisplay.MeterSegments, vm.TxCompDb),
            _ => VfdDisplay.SegmentsForSwr(vm.TxSwr),
        };
        MeterSwrKey.Lit = on && kind is VfdMidMeter.Swr or VfdMidMeter.Comp;
        MeterAlcKey.Lit = on && kind == VfdMidMeter.Alc;

        // Lamps.
        OnAirLamp.Lit = tx;
        AtTuneLamp.Lit = on && vm.TunOn;
        SendKey.Lit = on && vm.MoxOn;
        ProcKey.Lit = on && vm.CompressorOn;
        VoxKey.Lit = on && vm.VoxOn;
        BreakInKey.Lit = on && vm.CwBreakIn;
        MoniKey.Lit = on && vm.MonitorOn;

        // Knobs.
        MicKnob.Value = vm.MicGainDb;
        PwrKnob.Maximum = vm.TunOn ? vm.TuneCeilingPct : vm.DriveCeilingPct;
        PwrKnob.Value = vm.TunOn ? vm.TunePct : vm.DrivePct;
        ProcInKnob.Value = vm.CompressorGainDb;
        VoxGainKnob.Value = -vm.VoxThresholdDb;
        VoxDelayKnob.Maximum = vm.VoxDelayMaximum;
        VoxDelayKnob.Value = vm.VoxDelayMs;
        MoniKnob.Value = vm.MonitorPct;
    }

    // Config > TX Audio can change the processor: read it again whenever the
    // window comes back to the front (Config closing, for one).
    private void WatchActivation(bool watch)
    {
        if (_activationWindow is { } old) old.Activated -= OnWindowActivated;
        _activationWindow = watch ? TopLevel.GetTopLevel(this) as Window : null;
        if (_activationWindow is { } w) w.Activated += OnWindowActivated;
    }

    private void OnWindowActivated(object? sender, EventArgs e)
    {
        if (_wired is { IsConnected: true } vm) _ = vm.LoadCompressorAsync();
    }
}
