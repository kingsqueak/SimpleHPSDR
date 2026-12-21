using CommunityToolkit.Mvvm.ComponentModel;
using SimpleHPSDR.Contracts;
using SimpleHPSDR.Engine;

namespace SimpleHPSDR.ViewModels;

/// <summary>
/// A USB receiver's own front end (SDRplay RSP, RTL-SDR), in place of the HPSDR attenuator and preamp:
/// antenna socket, LNA step (automatic or by hand), IF gain, the MW/FM notch, the bias T, a
/// frequency correction, zero IF, and an overload light. The engine saves each change for the
/// receiver's serial number and puts it back at the next connect. Read once a second with the
/// state; a change is sent at once, the latest winning while one is in flight.
/// </summary>
public sealed partial class MainViewModel
{
    /// <summary>The connected radio is a USB receiver: its controls replace ATT and the preamp,
    /// and the transmit controls are hidden.</summary>
    [ObservableProperty] private bool _isUsbRadio;
    public bool IsNotUsbRadio => !IsUsbRadio;
    partial void OnIsUsbRadioChanged(bool value)
    {
        OnPropertyChanged(nameof(IsNotUsbRadio));
        OnPropertyChanged(nameof(HasDiversity));
    }

    [ObservableProperty] private string[] _usbAntennaChoices = [];
    [ObservableProperty] private string? _usbAntenna;
    [ObservableProperty] private bool _showUsbAntenna;

    [ObservableProperty] private bool _usbAutoLna;
    [ObservableProperty] private double _usbLnaStep;
    [ObservableProperty] private double _usbLnaMax = 1;
    [ObservableProperty] private string _usbLnaText = "";
    /// <summary>What the front-end gain is called: "LNA" on an RSP, "Gain" on an RTL-SDR (its tuner's gain steps).</summary>
    [ObservableProperty] private string _usbGainName = "LNA";
    [ObservableProperty] private string _usbAutoGainName = "Auto LNA";
    /// <summary>A line about the front end now (an RTL-SDR's tuner, or HF by direct sampling); empty for none.</summary>
    [ObservableProperty] private string _usbFrontEndNote = "";
    private double[] _usbGainStepsDb = [];

    [ObservableProperty] private bool _usbHasIfGain;
    [ObservableProperty] private bool _usbIfAuto;
    /// <summary>IF gain in dB above the least the receiver has (the engine counts it as a reduction).</summary>
    [ObservableProperty] private double _usbIfGain;
    [ObservableProperty] private double _usbIfGainMax = 39;
    [ObservableProperty] private string _usbIfGainText = "";

    [ObservableProperty] private bool _usbHasFmNotch;
    [ObservableProperty] private bool _usbFmNotch;
    [ObservableProperty] private bool _usbHasBiasT;
    [ObservableProperty] private bool _usbBiasT;
    [ObservableProperty] private string _usbBiasTText = "Bias T";
    [ObservableProperty] private string _usbBiasTTip = "";
    [ObservableProperty] private decimal _usbPpm;
    [ObservableProperty] private bool _usbHasZeroIf;
    [ObservableProperty] private bool _usbZeroIf;
    // HDR mode: an RSPdx or RSPdx-R2 through simplersp, below 2 MHz.
    [ObservableProperty] private bool _usbHasHdr;
    [ObservableProperty] private bool _usbHdr;
    [ObservableProperty] private string[] _usbHdrWidthChoices = [];
    [ObservableProperty] private string? _usbHdrWidth;
    [ObservableProperty] private string _usbHdrText = "";
    private const string HdrWidthAuto = "Follows the span";
    private static string HdrWidthName(int khz) => khz == 0 ? HdrWidthAuto : khz < 1000 ? $"{khz} kHz" : $"{khz / 1000.0:0.#} MHz";
    private int[] _usbHdrWidthsKhz = [];

    /// <summary>A rig link is running beside this receiver (Config > Rig): bias T is refused, since the
    /// receiver's antenna shares a feed with the rig's transmitter.</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(UsbBiasTAllowed))] private bool _rigLinkActive;
    public bool UsbBiasTAllowed => !RigLinkActive;
    public const string BiasTLockedText =
        "Bias T stays off while a rig link is set up: the receiver's antenna may share a feed with a transmitter.";
    /// <summary>The rig is transmitting: the display is marked (and the receiver muted, unless Config > Rig says not).</summary>
    [ObservableProperty] private bool _rigTransmitting;
    /// <summary>The rig link's state, for the receiver panel: empty with no link.</summary>
    [ObservableProperty] private string _rigLinkText = "";

    /// <summary>The receiver's converter overloaded in the last second.</summary>
    [ObservableProperty] private bool _usbOverload;
    /// <summary>The front-end button's text: the receiver's total gain.</summary>
    [ObservableProperty] private string _usbGainText = "";
    [ObservableProperty] private string _usbStatusText = "";

    private bool _applyingUsb;
    private int _usbMaxIfGr = 59;
    private string? _usbBiasTSocket;
    private long _usbOverloads = -1;
    private DateTime _usbEditedUtc;
    private UsbReceiverChange? _usbPending;
    private bool _usbSending;

    // After the connect: a USB receiver shows its own controls; any other radio hides them.
    private async Task LoadUsbReceiverAsync(RadioChoice radio)
    {
        IsUsbRadio = radio.Usb;
        _usbOverloads = -1;
        UsbOverload = false;
        if (!radio.Usb) SetReceiverMaxHz(0);
        if (!radio.Usb || _client is null) return;
        try { ApplyUsbStatus(await _client.GetUsbReceiverAsync(), settingsToo: true); }
        catch (Exception) { }
    }

    /// <summary>From each state read: the rig link beside a USB receiver, if one is running.</summary>
    private void ApplyRigLinkState(StateDto s)
    {
        RigLinkActive = s.RigLink is not null;
        RigTransmitting = s.RigTransmitting;
        RigKeyAvailable = s.RigKeyAvailable;
        RigLinkText = s.RigLink switch
        {
            null => "",
            "connected" => s.RigKeyed ? "Rig: transmitting (keyed from here)"
                : s.RigTransmitting ? "Rig: transmitting"
                : s.RigKeyAvailable ? "Rig: connected · MOX keys it" : "Rig: connected",
            "opening" => "Rig: opening its port",
            "notAnswering" => "Rig: not answering (Config > Rig)",
            "poweredOff" => "Rig: switched off",
            "portError" => "Rig: port error (Config > Rig)",
            var other => $"Rig: {other}",
        };
    }

    private void ForgetUsbReceiver()
    {
        RigLinkActive = false;
        RigTransmitting = false;
        RigKeyAvailable = false;
        RigLinkText = "";
        IsUsbRadio = false;
        UsbOverload = false;
        _usbPending = null;
        SetReceiverMaxHz(0);
    }

    private async Task PollUsbReceiverAsync()
    {
        if (!IsUsbRadio || _client is null) return;
        try
        {
            // Not over a change the operator is still making: the reply to it puts the controls right.
            bool editing = _usbSending || DateTime.UtcNow - _usbEditedUtc < TimeSpan.FromSeconds(1.5);
            ApplyUsbStatus(await _client.GetUsbReceiverAsync(), settingsToo: !editing);
        }
        catch (Exception) { }
    }

    private void ApplyUsbStatus(UsbReceiverDto r, bool settingsToo)
    {
        if (!r.Connected) return;
        SetReceiverMaxHz(r.MaxFrequencyHz);
        _applyingUsb = true;
        try
        {
            if (settingsToo)
            {
                UsbAntennaChoices = r.Antennas ?? [];
                UsbAntenna = r.Antenna;
                ShowUsbAntenna = UsbAntennaChoices.Length > 1;
                UsbLnaMax = Math.Max(1, r.MaxGainStep);
                UsbAutoLna = r.AutoGain;
                UsbLnaStep = Math.Min(r.GainStep, r.MaxGainStep);
                UsbHasIfGain = r.HasIfGain;
                _usbMaxIfGr = r.MaxIfGainReductionDb;
                UsbIfGainMax = Math.Max(1, r.MaxIfGainReductionDb - r.MinIfGainReductionDb);
                UsbIfAuto = r.IfAuto;
                UsbHasFmNotch = r.HasFmNotch;
                UsbFmNotch = r.FmNotch;
                UsbHasBiasT = r.HasBiasT;
                UsbBiasT = r.BiasT;
                UsbPpm = (decimal)Math.Round(r.Ppm, 1);
                UsbHasZeroIf = r.HasZeroIf;
                UsbZeroIf = r.ZeroIf;
                UsbHasHdr = r.HasHdr;
                UsbHdr = r.Hdr;
                int[] widths = [0, .. r.HdrBandwidthsKhz ?? []];
                if (!widths.SequenceEqual(_usbHdrWidthsKhz))
                {
                    _usbHdrWidthsKhz = widths;
                    UsbHdrWidthChoices = [.. widths.Select(HdrWidthName)];
                }
                UsbHdrWidth = HdrWidthName(r.HdrBandwidthKhz);
            }
            UsbHdrText = !r.HasHdr ? ""
                : r.HdrActive ? $"In use, {HdrWidthName(r.ActiveHdrBandwidthKhz)} wide"
                : r.Hdr ? "Starts below 2 MHz" : "Off";
            // What the automatic loops move: always shown as it is now.
            if (settingsToo || UsbIfAuto) UsbIfGain = r.MaxIfGainReductionDb - r.IfGainReductionDb;
            UsbGainName = r.GainName ?? "LNA";
            UsbAutoGainName = UsbGainName == "LNA" ? "Auto LNA" : "Auto gain";
            UsbFrontEndNote = r.Note ?? "";
            _usbGainStepsDb = r.GainStepsDb ?? [];
            if (_usbGainStepsDb.Length > 0)
                // An RTL-SDR's steps are its tuner's gains: say them in dB. While direct sampling there are none.
                UsbLnaText = r.MaxGainStep == 0 ? "none (direct sampling)"
                    : r.AutoGain ? $"{StepDb(r.ActiveGainStep):0.#} dB (auto, up to {StepDb(Math.Min(r.GainStep, r.MaxGainStep)):0.#})"
                    : $"{StepDb(r.ActiveGainStep):0.#} dB";
            else
                UsbLnaText = r.AutoGain
                    ? $"step {r.ActiveGainStep} (auto, from {Math.Min(r.GainStep, r.MaxGainStep)})"
                    : $"step {r.ActiveGainStep} of {r.MaxGainStep}";
            UsbIfGainText = $"{r.MaxIfGainReductionDb - r.IfGainReductionDb} dB" + (r.IfAuto ? " (auto)" : "");
            _usbBiasTSocket = r.BiasTAntenna;
            string socket = r.BiasTAntenna ?? "its antenna socket";
            UsbBiasTText = r.BiasTAntenna is { } a ? $"Bias T ({a})" : "Bias T";
            UsbBiasTTip = $"Puts DC on {socket} to power a preamp at the antenna. Only with one there: never on a"
                + " socket wired to a transmitter's receive output or an antenna split, and never into a coax switch or"
                + " a tuner that passes DC.";
            bool newOverload = _usbOverloads >= 0 && r.OverloadCount > _usbOverloads;
            _usbOverloads = r.OverloadCount;
            UsbOverload = r.Overloaded || newOverload;
            UsbGainText = $"{r.GainDb:F0} dB";
            UsbStatusText = $"{r.Model} {r.Serial} · total gain {r.GainDb:F0} dB"
                + (r.LostSamples > 0 ? $" · {r.LostSamples:N0} samples lost" : "");
        }
        finally { _applyingUsb = false; }
    }

    private double StepDb(int step) => _usbGainStepsDb[Math.Clamp(step, 0, _usbGainStepsDb.Length - 1)];

    // ---- the operator's changes ---------------------------------------------------------------

    partial void OnUsbAntennaChanged(string? value)
    {
        if (value is null) return;
        if (!_applyingUsb && _radio is { Usb: true, Serial: { } serial })
        {
            // The picker offers the same socket next time.
            _settings.UsbAntennas[serial] = value;
            _settings.Save();
        }
        SendUsb(new UsbReceiverChange { Antenna = value });
    }

    partial void OnUsbAutoLnaChanged(bool value) => SendUsb(new UsbReceiverChange { AutoGain = value });
    partial void OnUsbLnaStepChanged(double value) => SendUsb(new UsbReceiverChange { GainStep = (int)Math.Round(value) });

    partial void OnUsbIfAutoChanged(bool value) =>
        // Off: held where it is now, not where it was last set by hand.
        SendUsb(new UsbReceiverChange { IfAuto = value, IfGainReductionDb = value ? null : IfGrOf(UsbIfGain) });

    partial void OnUsbIfGainChanged(double value)
    {
        if (UsbIfAuto) return;   // moved by the poll, not the operator
        SendUsb(new UsbReceiverChange { IfGainReductionDb = IfGrOf(value) });
    }

    private int IfGrOf(double gain) => _usbMaxIfGr - (int)Math.Round(gain);

    partial void OnUsbFmNotchChanged(bool value) => SendUsb(new UsbReceiverChange { FmNotch = value });

    partial void OnUsbBiasTChanged(bool value)
    {
        SendUsb(new UsbReceiverChange { BiasT = value });
        if (value && !_applyingUsb) Status = $"Bias T on: DC is on {_usbBiasTSocket ?? "the antenna socket"}.";
    }

    partial void OnUsbPpmChanged(decimal value) => SendUsb(new UsbReceiverChange { Ppm = (double)value });

    partial void OnUsbHdrChanged(bool value) => SendUsb(new UsbReceiverChange { Hdr = value });

    partial void OnUsbHdrWidthChanged(string? value)
    {
        int at = value is null ? -1 : Array.IndexOf(UsbHdrWidthChoices, value);
        if (at >= 0 && at < _usbHdrWidthsKhz.Length) SendUsb(new UsbReceiverChange { HdrBandwidthKhz = _usbHdrWidthsKhz[at] });
    }

    partial void OnUsbZeroIfChanged(bool value)
    {
        SendUsb(new UsbReceiverChange { ZeroIf = value });
        if (!_applyingUsb) Status = "The receiver restarts for the change of IF: a second or two of silence.";
    }

    private async void SendUsb(UsbReceiverChange change)
    {
        if (_applyingUsb || _applyingState || !IsUsbRadio || _client is not { } client) return;
        _usbEditedUtc = DateTime.UtcNow;
        _usbPending = _usbPending is null ? change : _usbPending.Then(change);
        if (_usbSending) return;
        _usbSending = true;
        try
        {
            while (_usbPending is { } next)
            {
                _usbPending = null;
                try
                {
                    var reply = await client.SetUsbReceiverAsync(next);
                    ApplyUsbStatus(reply, settingsToo: _usbPending is null);
                }
                catch (Exception ex)
                {
                    Status = $"The receiver did not take the change: {ex.Message}";
                    // Put the controls back to what the receiver has (a refused bias T un-ticks).
                    if (_usbPending is null)
                        try { ApplyUsbStatus(await client.GetUsbReceiverAsync(), settingsToo: true); }
                        catch (Exception) { }
                }
            }
        }
        finally
        {
            _usbSending = false;
            _usbEditedUtc = DateTime.UtcNow;
        }
    }
}
