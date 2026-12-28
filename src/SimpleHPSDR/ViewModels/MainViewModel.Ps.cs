using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using SimpleHPSDR.Engine;
using SimpleHPSDR.Contracts;

namespace SimpleHPSDR.ViewModels;

/// <summary>PureSignal (WDSP calcc/iqc adaptive predistortion) and the
/// two-tone generator used to calibrate it.</summary>
public sealed partial class MainViewModel
{
    private PsMetersFrame _latestPs;
    private int _psScheduled;
    private bool _psStalled;

    /// <summary>Highest TX envelope seen in the latest transmission (0 if
    /// none yet).</summary>
    public double MeasuredTxPeak { get; private set; }

    /// <summary>The HW peak that measurement works out to (0 if none yet).</summary>
    public double MeasuredHwPeak => MeasuredTxPeak > 0 ? PsPeak.FromSignal(MeasuredTxPeak, TxShareOfFull) : 0;

    // The latest transmission was a test signal (2-TONE or PS CAL).
    private volatile bool _txIsTest;
    private double _twoToneMag;
    private double TxShareOfFull => PsPeak.Level(_txIsTest, _twoToneMag);

    // The engine's MaxTxEnvelope is a peak held for 2 s, and key-on carries a
    // transient (0.310 against a steady 0.284 on a G2), so only readings from
    // this long after key-down describe the steady signal.
    private static readonly TimeSpan PeakSettle = TimeSpan.FromSeconds(2.2);
    private long _keyDownTicks;              // UTC ticks of the latest key-down, 0 when unkeyed

    // Set once a not-correcting frame arrives in the current key-down. The
    // first frame after key-down repeats the engine's cached meters from the
    // previous transmission (Correcting included), so PS CAL only trusts
    // Correcting after seeing its reset take effect.
    private volatile bool _psSawNotCorrecting;

    private void ResetFreshFit() => _psSawNotCorrecting = false;

    private DateTime? _keyedSince;
    private bool _rekeyToApply;
    private bool _hwPeakCorrected;             // it's correcting, and the next test signal will do better
    private bool _hwPeakAdjustedThisTx;
    private const byte CalStateCollect = 4;   // calcc LCOLLECT

    [ObservableProperty] private bool _psOn;
    /// <summary>PureSignal is on and correcting: the PS button shows green.</summary>
    [ObservableProperty] private bool _psLocked;
    [ObservableProperty] private bool _twoToneOn;
    [ObservableProperty] private string _psStatus = "Off";
    /// <summary>off, ok, warn or bad: picks the badge colour.</summary>
    [ObservableProperty] private string _psLevel = "off";
    [ObservableProperty] private string _psFeedbackText = "";
    /// <summary>What PureSignal is doing and what to do about it, in plain words.</summary>
    [ObservableProperty] private string _psAdvice = "";
    /// <summary>"Signal peak 0.590 · HW peak 0.612", with a tick when they suit each other.</summary>
    [ObservableProperty] private string _psPeakText = "";
    private double _psHwPeak;

    private const int MaxFeedbackAttnDb = 31;      // radio's TX-feedback attenuator range 0..31
    private int _psAttnDb;
    private bool _psExternal;
    private bool _psRangeWarned;

    private void WirePureSignal(StationClient client)
    {
        client.PsMeters += f =>
        {
            _latestPs = f;
            long keyDown = Interlocked.Read(ref _keyDownTicks);
            if (keyDown != 0)
            {
                if (!f.Correcting) _psSawNotCorrecting = true;
                if (TwoToneOn || PsCalibrating) _txIsTest = true;
                if (f.MaxTxEnvelope > 0 && DateTime.UtcNow.Ticks - keyDown >= PeakSettle.Ticks)
                    MeasuredTxPeak = f.MaxTxEnvelope;
            }
            if (Interlocked.Exchange(ref _psScheduled, 1) == 0)
                Dispatcher.UIThread.Post(() =>
                {
                    _psScheduled = 0;
                    TrackPsFits(_latestPs);
                    UpdatePsStatus();
                });
        };
    }

    private void LoadPureSignal(StateDto s)
    {
        FollowTwoToneTones(s);
        _psAttnDb = s.PsTxFeedbackAttenuationDb;
        SetPsExternal(s.PsFeedbackSource == PsFeedbackSource.External);
        KeepPsFeedbackSource();
        _applyingTx = true;
        PsOn = s.PsEnabled;
        TwoToneOn = s.TwoToneEnabled;
        _twoToneMag = s.TwoToneMag;
        _applyingTx = false;
        _psStalled = s.PsCalibrationStalled;
        _psHwPeak = s.PsHwPeak;
        UpdatePsStatus();
    }

    /// <summary>The feedback source is a station setting: put back the one chosen in
    /// Config if the engine came up with something else.</summary>
    private void KeepPsFeedbackSource()
    {
        if (_settings.PsExternalFeedback is not { } wanted)
        {
            _settings.PsExternalFeedback = _psExternal;
            _settings.Save();
        }
        else if (wanted != _psExternal)
        {
            SetPsExternal(wanted);
            _ = Try(() => _client!.SetPsFeedbackSourceAsync(wanted ? PsFeedbackSource.External : PsFeedbackSource.Internal, "connect: the saved choice"));
            Status = $"PureSignal feedback set to {(wanted ? "external" : "internal")}, as chosen in Config.";
        }
    }

    /// <summary>The saved corrections are kept per feedback source, so a change
    /// of source means starting from the other source's file for this band.</summary>
    private void SetPsExternal(bool external)
    {
        if (external == _psExternal) return;
        _psExternal = external;
        if (IsConnected) LoadPsCorrectionForBand(force: true);
    }

    /// <summary>From the 1 s state poll: two-tone and the stall flag have no frame.</summary>
    private void PollPureSignal(StateDto s)
    {
        FollowTwoToneTones(s);
        _applyingTx = true;
        TwoToneOn = s.TwoToneEnabled;
        _twoToneMag = s.TwoToneMag;
        PsOn = s.PsEnabled;
        _applyingTx = false;
        _psStalled = s.PsCalibrationStalled;
        _psHwPeak = s.PsHwPeak;
        _psAttnDb = s.PsTxFeedbackAttenuationDb;
        SetPsExternal(s.PsFeedbackSource == PsFeedbackSource.External);
        UpdatePsStatus();
        WarnIfFeedbackOutOfRange();
        _ = MaybeAdjustHwPeakAsync(s);
    }

    // Auto HW peak: it should be what the feedback reads with the transmitter
    // at full scale (see PsPeak). 2-TONE runs at a known level, so it measures
    // that; voice changes it only when it's over it or calibration is stuck.
    // At most once per transmission. The engine holds PureSignal changes until
    // unkey (changing calcc mid-transmission can splatter), so the new value
    // applies from the next key-down; the badge says so.
    private async Task MaybeAdjustHwPeakAsync(StateDto s)
    {
        if (PsIdleForCw) return;
        // PS CAL makes its own HW peak changes between bursts.
        if (PsCalibrating || !_settings.AutoHwPeak || !PsOn || _hwPeakAdjustedThisTx || _keyedSince is not { } since) return;
        var keyedFor = DateTime.UtcNow - since;
        bool stuck = s.PsCalibrationStalled
                     || (_latestPs.CalState == CalStateCollect && !_latestPs.Correcting
                         && keyedFor > TimeSpan.FromSeconds(3));
        // 2-TONE starts with the correction held off, and its start-up peak takes
        // about 4.5 s to clear from the reading.
        if (_txIsTest && keyedFor < TimeSpan.FromSeconds(5)) return;
        if (keyedFor < PeakSettle + TimeSpan.FromSeconds(0.3)
            || HwPeakTarget(s.PsHwPeak, stuck) is not { } target) return;

        _hwPeakAdjustedThisTx = true;
        await Try(async () =>
        {
            await _client!.SetPsAdvancedAsync(new PsAdvancedSetRequest(HwPeak: target));
            // Corrected for a better result, not because it was stuck: this
            // run still counts, so leave it showing Correcting.
            _hwPeakCorrected = !stuck && _latestPs.Correcting && _txIsTest;
            _rekeyToApply = !_hwPeakCorrected;
            UpdatePsStatus();
            Status = $"PureSignal: HW peak {s.PsHwPeak:0.0000} → {target:0.0000} to match your radio. "
                     + (_hwPeakCorrected ? "Run 2-TONE again for a better result." : "Unkey and key again to calibrate.");
        });
    }

    private double? HwPeakTarget(double current, bool stuck) =>
        PsPeak.Change(current, MeasuredTxPeak, TxShareOfFull, stuck);

    // Automatic attenuation keeps feedback in 128-181 only while the needed
    // attenuation fits 0..31 dB. At either end it can't do more; say so,
    // once per transmission, while correcting data is current.
    private void WarnIfFeedbackOutOfRange()
    {
        if (!PsOn || PsIdleForCw || _keyedSince is not { } since || _psRangeWarned
            || DateTime.UtcNow - since < TimeSpan.FromSeconds(3)) return;
        double fb = _latestPs.FeedbackLevel;
        string source = _psExternal ? "amplifier sample" : "feedback";
        if (fb > 181 && _psAttnDb >= MaxFeedbackAttnDb)
            Status = $"PureSignal: {source} too strong (FB {fb:0}) even at {MaxFeedbackAttnDb} dB attenuation. Add a fixed attenuator in the sample line.";
        else if (fb is > 0 and < 128 && _psAttnDb <= 0)
            Status = $"PureSignal: {source} too weak (FB {fb:0}) with no attenuation. Check the sample cable and coupler.";
        else
            return;
        _psRangeWarned = true;
    }

    partial void OnPsCalibratingChanged(bool value)
    {
        UpdatePsStatus();
        HoldPopups();
    }

    // The PS panel stays open while 2-TONE or PS CAL is on the air.
    private void HoldPopups() => SimpleHPSDR.Controls.PopupTimeout.Hold = TwoToneOn || PsCalibrating;

    partial void OnPsOnChanged(bool value)
    {
        UpdatePsStatus();
        if (_applyingTx || !IsConnected) return;
        if (value) OfferPsSetup();
        _ = Try(async () =>
        {
            await _client!.SetPsAsync(value);
            if (value) LoadPsCorrectionForBand(force: true);
        });
    }

    partial void OnTwoToneOnChanged(bool value)
    {
        if (RefuseKey(value, () => TwoToneOn = false)) return;
        OnPropertyChanged(nameof(ImdShown));
        HoldPopups();
        // PS CAL keys 2-TONE per burst and the poll follows it; its finally
        // restores the display once the whole run ends.
        if (!value && !PsCalibrating) RestoreAfterImd();
        if (_applyingTx || !IsConnected) return;
        CancelPsCalForOperatorKey();
        _ = value ? StartTwoToneAsync() : KeyAsync(() => _client!.SetTwoToneAsync(false), false);
    }

    // The dial must be centred before keying: the engine holds LO moves while keyed.
    private async Task StartTwoToneAsync()
    {
        await ZoomForImdAsync();
        if (!TwoToneOn) return;          // turned off again meanwhile
        ImdText = "IMD: measuring…";
        // With PureSignal armed, each 2-TONE is a PureSignal test: start it
        // from no correction so the meter can show what PureSignal does.
        _psImdTest.Clear();
        _imdRunStart = null;
        // The last run's average is corrected signal: it must not be blended
        // into this run's first readings.
        _imdSampleAvg = null;
        ImdCompareText = "";
        if (PsOn)
        {
            await Try(() => _client!.ResetPsAsync(PsImdTest.HoldMs));
            // Turned off during the reset: its unkey has already gone out, so
            // a key-on now would transmit with the button off.
            if (!TwoToneOn || !IsConnected)
            {
                ImdText = "";
                return;
            }
            _latestPs = default;         // "Correcting" from before the reset
            _imdRunStart = DateTime.UtcNow;
        }
        await KeyAsync(() => _client!.SetTwoToneAsync(true), true);
    }

    // Feedback level is calcc's info[4], 0..256. Thetis colours it: about
    // 128-181 is right, lower means too little sample, higher too much.
    /// <summary>CW is sent straight to the radio, past the stage where
    /// PureSignal's correction is applied, so in CW the engine parks PureSignal
    /// and keeps the correction it has. 2-TONE and PS CAL still go through it.</summary>
    // It's the TX slice's mode that counts: in split, listening in CW while
    // transmitting SSB still uses PureSignal.
    private bool PsIdleForCw => (TxSlice().Mode is RxMode.CWL or RxMode.CWU) && !TwoToneOn && !PsCalibrating;

    private void UpdatePsStatus()
    {
        if (IsTransmitting)
        {
            // A fresh key-down after an adjustment runs with the new value.
            if (_keyedSince is null)
            {
                _rekeyToApply = _hwPeakCorrected = false;
                _txIsTest = TwoToneOn || PsCalibrating;
                ResetFreshFit();
                Interlocked.Exchange(ref _keyDownTicks, DateTime.UtcNow.Ticks);
            }
            _keyedSince ??= DateTime.UtcNow;
        }
        else
        {
            _keyedSince = null;
            _hwPeakAdjustedThisTx = false;
            _psRangeWarned = false;
            Interlocked.Exchange(ref _keyDownTicks, 0);
        }

        if (!PsOn)
        {
            (PsStatus, PsLevel, PsFeedbackText) = ("PS off", "off", "");
            PsLocked = false;
            PsAdvice = "PureSignal cleans up your transmitted signal. Press PS CAL with a dummy load connected to set it up.";
            PsPeakText = "";
            return;
        }
        if (PsIdleForCw)
        {
            (PsStatus, PsLevel, PsFeedbackText) = ("Not used in CW", "off", "");
            PsLocked = false;
            PsAdvice = "PureSignal isn't used in CW: a CW signal doesn't go through it. The correction you have is kept for your next voice transmission. 2-TONE and PS CAL work as usual.";
            PsPeakText = "";
            return;
        }
        var f = _latestPs;
        int fb = (int)Math.Round(f.FeedbackLevel);
        PsFeedbackText = IsTransmitting ? $"FB {fb} · {_psAttnDb} dB" : "";
        if (_rekeyToApply)
            (PsStatus, PsLevel) = ("Re-key to apply", "warn");
        else if (_psStalled)
            (PsStatus, PsLevel) = ("Stalled: HW peak", "bad");
        else if (f.Correcting)
            // The feedback level only means something while transmitting: a
            // correction loaded at start has none yet, and that isn't a fault.
            (PsStatus, PsLevel) = ("Correcting", !IsTransmitting || fb is >= 128 and <= 181 ? "ok" : "warn");
        else if (PsHeldForTest)
            (PsStatus, PsLevel) = ("Off for this reading", "off");
        else if (IsTransmitting)
            (PsStatus, PsLevel) = ("Calibrating", "warn");
        else
            (PsStatus, PsLevel) = ("Armed", "off");
        PsLocked = PsStatus == "Correcting";
        UpdatePsAdvice(f, fb);
    }

    /// <summary>The start of a 2-TONE test, while the engine holds the
    /// correction off to measure the signal without it.</summary>
    private bool PsHeldForTest => IsTransmitting && TwoToneOn && _imdRunStart is { } start
        && (DateTime.UtcNow - start).TotalMilliseconds < PsImdTest.HoldMs;

    private void UpdatePsAdvice(PsMetersFrame f, int fb)
    {
        double peak = MeasuredTxPeak, hw = _psHwPeak;
        PsPeakText = peak > 0 && hw > 0
            ? $"Signal peak {peak:0.000} · HW peak {hw:0.000} {(PsPeak.Suits(peak, hw, TxShareOfFull) ? "✓" : "✗")}"
            : "";
        string source = _psExternal ? "amplifier sample" : "feedback";
        PsAdvice =
            PsCalibrating ? "Calibrating with 2-TONE in short bursts. This takes a few seconds."
            : _rekeyToApply ? "HW peak was changed to suit your signal. Stop transmitting, then press PS CAL or transmit again."
            : _psStalled && peak > 0 && hw > 0 && peak / hw > PsPeak.HighShare
                ? "Your signal goes above HW peak, so calibration can't finish. Press PS CAL to fix it."
            : _psStalled && peak > 0 && hw > 0 && peak / hw < PsPeak.LowShare
                ? "Your signal doesn't reach HW peak, so calibration can't finish. Press PS CAL to fix it."
            : _psStalled ? $"Calibration can't finish. Check the {source} cable and that the right feedback source is chosen in Config > PureSignal, then press PS CAL."
            : f.Correcting && IsTransmitting && fb > 181 ? $"The {source} is too strong (FB {fb}). It's best between 128 and 181. Add an attenuator in the sample line."
            : f.Correcting && IsTransmitting && fb is > 0 and < 128 ? $"The {source} is too weak (FB {fb}). It's best between 128 and 181. Check the sample cable and coupler."
            : f.Correcting && _hwPeakCorrected ? "Working. HW peak was a little off for your radio, so it's been corrected. Run 2-TONE again for a better result."
            : f.Correcting ? "Working. It keeps adjusting from your voice as you talk. Run PS CAL again only after changing amplifier or how the sample is taken."
            : PsHeldForTest ? "PureSignal is held off for a moment to measure your signal without it. It starts by itself."
            : IsTransmitting && TwoToneOn ? "Learning your signal from 2-TONE. This takes a second or two."
            : IsTransmitting ? "Learning your signal. Keep talking for a few seconds, or press PS CAL (dummy load) to get there at once."
            : "Ready. It starts correcting a few seconds into your first over. PS CAL with a dummy load connected does it at once.";
    }
}
