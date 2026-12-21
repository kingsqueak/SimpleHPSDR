using System.Text.Json;
using SimpleHPSDR.Dsp;
using SimpleHPSDR.Engine;

namespace SimpleHPSDR;

/// <summary>Small JSON settings file in the app data directory.</summary>
public sealed class Settings
{
    public string? LastRadioIp { get; set; }
    public string? LastRadioMac { get; set; }
    public bool LastRadioP2 { get; set; }
    /// <summary>"P1", "P2" or "Usb" (a USB receiver, whose LastRadioIp is "usb:" and its serial).</summary>
    public string? LastRadioKind { get; set; }
    /// <summary>USB receivers: the antenna input each was last opened on, by serial.</summary>
    public Dictionary<string, string> UsbAntennas { get; set; } = [];
    public byte? LastRadioBoardId { get; set; }
    public bool AutoConnect { get; set; }
    public int SampleRate { get; set; } = 192_000;
    public int TuneStepHz { get; set; } = 100;
    /// <summary>CW window decoder: "Engine" or "DeepCW".</summary>
    public string CwDecoder { get; set; } = "Engine";
    public bool CwDecoderOn { get; set; }
    /// <summary>Put back word spaces the CW decoder missed.</summary>
    public bool CwWordForming { get; set; } = true;
    /// <summary>The release whose update note was closed with ✕.</summary>
    public string? UpdateDismissedVersion { get; set; }
    /// <summary>A click on the panadapter tunes to the nearest whole step.</summary>
    public bool SnapClickToStep { get; set; } = true;
    /// <summary>Transverters on or off, the last time Config applied it. The engine
    /// keeps this per radio model; like Thetis we keep one switch for every radio
    /// and set it on each connect. Null until first set: leave the engine alone.</summary>
    public bool? TransverterOn { get; set; }
    /// <summary>Keep PureSignal's HW peak just under the signal's measured
    /// peak: lower it when calibration stalls, raise it when the signal
    /// clearly exceeds it.</summary>
    public bool AutoHwPeak { get; set; } = true;
    /// <summary>The guided PureSignal setup has been finished (or skipped), so it
    /// no longer opens by itself.</summary>
    public bool PsSetupDone { get; set; }
    /// <summary>Save PureSignal's correction for each band after an over that
    /// updated it, and start from it on connect and on a band change. The
    /// engine keeps adapting from a loaded correction (fork .33), which the
    /// older "load at start" option could not do: there it stayed fixed.</summary>
    public bool PsRememberByBand { get; set; } = true;
    /// <summary>The TX audio profile last loaded or saved.</summary>
    public string? LastTxProfile { get; set; }
    /// <summary>Set once the engine's PTT release delay has been given the
    /// app's default, so a deliberate 0 later is left alone.</summary>
    public bool ReleaseDelayDefaulted { get; set; }
    /// <summary>Set once the shorter timing defaults (0.10.7) have replaced values
    /// still on the old ones: PTT release 275, RX resume 200 or 100, VOX delay 1000,
    /// and release 275 in saved TX profiles. Values the operator chose stay.</summary>
    public bool TimingDefaultsMoved { get; set; }
    /// <summary>MON and MON TX: the engine forgets them on restart.</summary>
    public bool MonitorPreview { get; set; }
    public bool MonitorOnTransmit { get; set; }
    /// <summary>The low starting monitor level has been applied once.</summary>
    public bool MonitorLevelDefaulted { get; set; }
    /// <summary>Panadapter trace range (dB).</summary>
    public double SpecMinDb { get; set; } = -130;
    public double SpecMaxDb { get; set; } = -60;
    /// <summary>Spec Min/Max follow the noise floor.</summary>
    public bool AutoSpectrum { get; set; } = true;
    /// <summary>With Auto on: how many dB of empty room the trace shows under the noise floor.</summary>
    public double AutoFloorLiftDb { get; set; }
    /// <summary>Spectrum share of the panadapter height (rest is waterfall).</summary>
    public double PanFraction { get; set; } = 0.38;
    /// <summary>The split at which Spec Min/Max fill the spectrum; dragged lower,
    /// the trace keeps that scale. Null until first set (then the split as it was).</summary>
    public double? SpecScaleFraction { get; set; }
    /// <summary>Auto AGC: how far above the noise floor the AGC threshold sits (Thetis default 20).</summary>
    public double AutoAgcOffsetDb { get; set; } = 20;
    /// <summary>Filter close-up averaging time in seconds (right-click it): short is lively, long shows the steady spread.</summary>
    public double CloseUpAverageSec { get; set; } = 0.05;
    /// <summary>Filter close-up fill in waterfall colours (true) or the plain spectrum fill (false).</summary>
    public bool CloseUpColoured { get; set; } = true;
    /// <summary>Filter close-up from the engine's own fine spectrum (true) or cut from the panadapter (false).</summary>
    public bool CloseUpHighRes { get; set; } = true;
    /// <summary>Set once the release that turned high resolution and the colour fill
    /// back on for everyone has done so; after that the operator's choice stands.</summary>
    public bool CloseUpDefaultsApplied { get; set; }
    /// <summary>Set once a Raspberry Pi has had high resolution turned off (it starts
    /// off there: the fine spectrum is extra work a Pi feels); after that the
    /// operator's choice stands.</summary>
    public bool CloseUpPiDefaultApplied { get; set; }
    /// <summary>High-resolution close-up detail: 0 = 4 Hz, 1 = 2 Hz, 2 = 1 Hz bins.</summary>
    public int CloseUpDetail { get; set; } = 1;
    /// <summary>Where the dial sits across the panadapter, -90 to +90 (% of half the span).</summary>
    public double DialPosition { get; set; }
    /// <summary>RX2's own Centre, and the span its Zoom button returns to.</summary>
    public double DialPositionB { get; set; }
    public double ZoomOnFineB { get; set; } = 4;
    /// <summary>RX1's share of the room the two panadapters have, 0.2 to 0.8 (the bar between them drags it).</summary>
    public double PanSplit { get; set; } = 0.5;
    /// <summary>B1 listens on the radio's Rx2 jack (its second ADC) instead of the main antenna.</summary>
    public bool SliceBOnRx2Jack { get; set; }
    /// <summary>The bands (antenna band names: "160m", "Xvtr") where the RX antenna is the Rx2 jack:
    /// A1 listens on the second ADC there instead of ANT1 to ANT3.</summary>
    public List<string> RxOnRx2JackBands { get; set; } = [];
    /// <summary>Send the callsign in CW, mixed into voice transmissions, at least every interval.</summary>
    public bool CwIdAuto { get; set; }

    /// <summary>RX2's panadapter beside RX1's rather than below it.</summary>
    public bool PanadaptersSideBySide { get; set; }
    /// <summary>The band plan has been chosen at first start; the engine keeps it after that.</summary>
    public bool BandPlanDefaulted { get; set; }
    /// <summary>No band plan restrictions at all. The engine still holds a
    /// plan, which PA calibration uses for its test frequencies.</summary>
    public bool GeneralCoverage { get; set; }
    /// <summary>SWR levels for MOX: an amber warning, and where the app stops
    /// transmit. The engine still stops MOX at 2.5:1 by itself.</summary>
    public double SwrWarnAt { get; set; } = 2.0;
    /// <summary>What the Amp button switches besides the drive limits: "None",
    /// "Output" (a radio output wired to the amplifier's key input) or "Rf2k"
    /// (an RF2K-S amplifier, over the network).</summary>
    public string AmpSwitch { get; set; } = "None";
    public int AmpOutputPin { get; set; } = 1;
    public string AmpAddress { get; set; } = "";
    public double SwrStopAt { get; set; } = SwrWatch.EngineLimit;
    /// <summary>Outside the band plan: block transmit, or only warn.</summary>
    public bool BandPlanBlocks { get; set; }
    /// <summary>The parametric TX EQ; the engine holds only its ten-point result.</summary>
    public ParametricEqSettings ParametricEq { get; set; } = ParametricEqSettings.Default;
    /// <summary>Receive audio goes to the radio's speaker jack, not the computer.</summary>
    public bool AudioToRadio { get; set; }
    /// <summary>The real mic gain while a CW keyboard hold has it muted; set back on
    /// the next connect if the app stops mid-hold.</summary>
    public int? CwHeldMicDb { get; set; }
    /// <summary>Main window's normal (not maximised) size and position; null until it has closed once.</summary>
    public double? MainWidth { get; set; }
    public double? MainHeight { get; set; }
    public int? MainX { get; set; }
    public int? MainY { get; set; }
    public bool MainMaximized { get; set; }
    /// <summary>Mini window size, kept between uses.</summary>
    public double MiniWidth { get; set; } = 440;
    public double MiniHeight { get; set; } = 250;
    /// <summary>Mini window position; null until it has been used.</summary>
    public int? MiniX { get; set; }
    public int? MiniY { get; set; }
    /// <summary>SimpleStudio window size and position; null until it has been closed once.</summary>
    public double? StudioWidth { get; set; }
    public double? StudioHeight { get; set; }
    public int? StudioX { get; set; }
    public int? StudioY { get; set; }
    /// <summary>VOX: mic level that keys, and how long it holds after you stop.</summary>
    public double VoxThresholdDb { get; set; } = -30;
    public double VoxDelayMs { get; set; } = TimingDefaults.VoxDelayMs;
    /// <summary>VOX headphone mode: Mon and TX Mon keep working while VOX is on.</summary>
    public bool VoxHeadphones { get; set; }
    /// <summary>Correction to the PWR display from an external meter, in dB.</summary>
    public double PowerMeterTrimDb { get; set; }
    /// <summary>ID timer: a reminder on the clock's marks while connected.</summary>
    public bool IdTimerOn { get; set; }
    /// <summary>ID timer interval in minutes, one of <see cref="IdTimerChoices"/>.
    /// The marks fall on the clock: at 10, on :00, :10, :20 and so on.</summary>
    public int IdTimerMinutes { get; set; } = 10;
    /// <summary>The intervals Config offers. Each divides the hour, so the marks
    /// line up on the clock every hour.</summary>
    public static readonly int[] IdTimerChoices = [5, 10, 15, 20, 30, 60];
    /// <summary><see cref="IdTimerMinutes"/>, or 10 if the file holds something else.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int IdTimerInterval => Array.IndexOf(IdTimerChoices, IdTimerMinutes) >= 0 ? IdTimerMinutes : 10;
    /// <summary>A .wav to play for it, or null for the built-in beeps.</summary>
    public string? IdTimerWav { get; set; }
    /// <summary>ID timer sound level, 0 to 100.</summary>
    public int IdTimerVolume { get; set; } = 30;
    /// <summary>Extra level for recordings transmitted from the recorder, dB.</summary>
    public double RecorderTxGainDb { get; set; }
    /// <summary>The recorder records the microphone (voice keyer messages) instead of the receiver.</summary>
    public bool RecorderFromMic { get; set; }
    /// <summary>The four voice keyer buttons right of REC: a label and a recording each.</summary>
    public List<VoiceKeyerSetting> VoiceKeyer { get; set; } = [];
    /// <summary>Show the voice keyer buttons over the waterfall on the touch layout.</summary>
    public bool VoiceKeyerOnTouch { get; set; }
    /// <summary>The ANAN G2's front panel through p2app (only on a G2 / G2-1K).</summary>
    public bool G2PanelOn { get; set; } = true;
    /// <summary>A Ulanzi Dial (Bluetooth) as a tuning knob and buttons. Mac only so far.</summary>
    public bool DialOn { get; set; }
    /// <summary>FreeDV RADE: shaping of the mic before the encoder (engine defaults).</summary>
    public bool RadeMicAgc { get; set; }
    public double RadeMicAgcTargetDb { get; set; } = -18;
    public bool RadeMicEq { get; set; }
    public double RadeMicBassDb { get; set; }
    public double RadeMicMidDb { get; set; }
    public double RadeMicTrebleDb { get; set; }
    /// <summary>FreeDV RADE squelch, mic gate and TX level (engine defaults).</summary>
    public bool RadeRxSquelch { get; set; } = true;
    public double RadeRxHoldMs { get; set; } = 250;
    public double RadeRxMinSnrDb { get; set; } = -10;
    public bool RadeMicGate { get; set; } = true;
    /// <summary>Mic expander shown on the TX Audio page while neither is on:
    /// 0 = SimpleExpander, 1 = the WDSP gate.</summary>
    public int TxExpanderType { get; set; }
    public double RadeMicGateOpenDb { get; set; } = 14;
    public double RadeMicGateHangMs { get; set; } = 250;
    public double RadeTxLevelDb { get; set; } = -6;
    public int G2PanelPort { get; set; } = 19090;
    /// <summary>Changes from the default panel map: "B4:47" (button 47 on the
    /// original G2 panel) or "E5:9" (encoder 9 on the G2 Ultra) to an action name.</summary>
    public Dictionary<string, string> G2PanelMap { get; set; } = [];
    /// <summary>While transmitting, the waterfall's colours span this many dB
    /// below the signal's own peak, so the shape of the transmit audio shows
    /// instead of one saturated block. 0 keeps the receive range.</summary>
    public int TxWaterfallRangeDb { get; set; } = 70;
    /// <summary>System, Dark or Light.</summary>
    public string Theme { get; set; } = "System";
    /// <summary>Main window layout: Automatic (touch on screens narrower
    /// than 1080), Desktop, Touch or Retro.</summary>
    public string Layout { get; set; } = "Automatic";
    /// <summary>Retro layout: the panadapter above the front panel (its SCOPE key).</summary>
    public bool RetroSpectrum { get; set; } = true;
    /// <summary>Retro layout: the DIM key, the drawn display at half brightness.</summary>
    public bool RetroDim { get; set; }
    /// <summary>Retro layout: the display's middle meter on transmit, Swr, Comp or Alc (the METER keys).</summary>
    public string RetroMeter { get; set; } = "Swr";
    /// <summary>Desktop layout: the controls in a panel at the side of the panadapter instead of above and below it.</summary>
    public bool SidePanel { get; set; }
    /// <summary>The extra meters (SNR, AGC, the transmit chain) are open.</summary>
    public bool MetersExpanded { get; set; }
    /// <summary>Two receivers on: where RX1 sits between the left ear (-100)
    /// and the right (+100), with RX2 opposite; 0 = both in both ears.</summary>
    public int RxPan { get; set; }
    /// <summary>The side panel's width (the bar at its left edge drags it).</summary>
    public double SideRailWidth { get; set; } = 410;
    /// <summary>SimpleHPSDR runs on an ANAN-G2's own computer (Linux arm64 only).</summary>
    public bool G2Computer { get; set; }
    /// <summary>Config > Colors: names from SpectrumLook's lists.</summary>
    public string SpecLineColor { get; set; } = "Blue";
    public string SpecFillColor { get; set; } = "Blue";
    /// <summary>How solid the fill under the spectrum line is, 0 to 100 %
    /// (with a gradient, at its top).</summary>
    public int SpecFillOpacity { get; set; } = SpectrumLook.DefaultFillOpacity;
    /// <summary>The fill shades from its own colour at the top into a second
    /// colour, with its own strength, between two heights (0 % is the top of
    /// the spectrum, 100 % the bottom).</summary>
    public bool SpecFillGradient { get; set; }
    public string SpecFillGradientColor { get; set; } = "Purple";
    public int SpecFillGradientOpacity { get; set; } = SpectrumLook.DefaultFillGradientOpacity;
    public int SpecFillGradientStart { get; set; }
    public int SpecFillGradientEnd { get; set; } = 100;
    public string SpecBackground { get; set; } = "Black";
    public string SpecBackgroundFade { get; set; } = "None";
    public string WaterfallPalette { get; set; } = "Classic";
    /// <summary>The grid lines over the spectrum (frequency and dB): colour and
    /// how solid, 0 to 100 %. At 100 they are as plain as the AGC line.</summary>
    public string SpecGridColor { get; set; } = "Grey";
    public int SpecGridOpacity { get; set; } = SpectrumLook.DefaultGridOpacity;
    /// <summary>The shading over the receive filter on the spectrum, the
    /// waterfall and the filter close-up: colour and how solid, 0 to 100 %. An inactive slice's is half
    /// as solid.</summary>
    public string SpecPassbandColor { get; set; } = "White";
    public int SpecPassbandOpacity { get; set; } = SpectrumLook.DefaultPassbandOpacity;
    /// <summary>The band strip along the top of the spectrum.</summary>
    public bool BandStrip { get; set; } = true;
    /// <summary>How solid the band strip's colours are, 0.2 to 1.</summary>
    public double BandStripOpacity { get; set; } = 1.0;
    /// <summary>The default SSB filter buttons have been written to the engine.</summary>
    public bool FilterDefaultsApplied { get; set; }
    /// <summary>The same for the AM and SAM buttons.</summary>
    public int AmFilterDefaultsVersion { get; set; }
    /// <summary>Zoom level the Zoom button goes to (2-32).</summary>
    public int ZoomOnLevel { get; set; } = 4;
    /// <summary>The last zoom used (smooth, 1.25 to 32), for the Zoom button.</summary>
    public double ZoomOnFine { get; set; } = 4;
    /// <summary>Waterfall POP contrast.</summary>
    public bool WaterfallPop { get; set; }
    /// <summary>The TX filter's cuts follow the transmitting slice's RX filter.</summary>
    public bool TxFilterFollowsRx { get; set; } = true;
    /// <summary>The TX cuts of the loaded profile or last set in Config. The engine keeps
    /// separate cuts for FM and DSB, so the app carries these into every mode.</summary>
    public int? TxLowCutHz { get; set; }
    public int? TxHighCutHz { get; set; }
    /// <summary>PureSignal's feedback source, External when true. It belongs to the
    /// station, not to a band, mode or TX profile; null until the first connect.</summary>
    public bool? PsExternalFeedback { get; set; }
    /// <summary>SWL guide: column to sort by, direction, and language shown ("" for all).</summary>
    public string GuideSort { get; set; } = "Status";
    public bool GuideSortAscending { get; set; } = true;
    public string GuideLanguage { get; set; } = "";
    /// <summary>Last frequency used on each band, keyed by band name.</summary>
    public Dictionary<string, long> BandMemory { get; set; } = [];
    /// <summary>Settings per band and mode, keyed "40m|DIGU".</summary>
    public Dictionary<string, ModeMemory> ModeMemories { get; set; } = [];
    /// <summary>The mode last used on each band.</summary>
    public Dictionary<string, int> BandLastMode { get; set; } = [];
    /// <summary>The 48 Mem buttons (tabs A, B, C of 16), the same on every band; null = open.</summary>
    public MemorySlot?[] Memories { get; set; } = new MemorySlot?[48];

    private static string FilePath => Path.Combine(EngineHost.DataDir, "settings.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>A Raspberry Pi: little processor to spare, so some defaults are lighter.</summary>
    public static bool IsRaspberryPi { get; } = ReadIsRaspberryPi();

    private static bool ReadIsRaspberryPi()
    {
        if (!OperatingSystem.IsLinux()) return false;
        try { return File.ReadAllText("/proc/device-tree/model").Contains("Raspberry Pi", StringComparison.Ordinal); }
        catch (Exception) { return false; }
    }

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch (JsonException)
        {
            // Keep the damaged file: the next save would otherwise overwrite
            // every setting in it with defaults.
            try { File.Copy(FilePath, FilePath + ".bad", overwrite: true); } catch (IOException) { }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return new();
    }

    /// <summary>
    /// Saves soon: half a second after the last change, so dragging a slider or
    /// the panadapter split writes the file once, not on every step. On the UI
    /// thread, where the settings are changed, so the write never races an edit.
    /// Quitting (and anything that reads the file) calls SaveNow / Flush.
    /// </summary>
    public void Save()
    {
        if (!Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            SaveNow();
            return;
        }
        _pending = this;
        _saveTimer ??= new Avalonia.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(500),
            Avalonia.Threading.DispatcherPriority.Background, (_, _) => Flush());
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    /// <summary>Writes any delayed save now.</summary>
    public static void Flush()
    {
        _saveTimer?.Stop();
        var s = _pending;
        _pending = null;
        s?.SaveNow();
    }

    /// <summary>Writes the file now. Beside the real file and moved over it,
    /// so a crash can't leave half a settings file.</summary>
    public void SaveNow()
    {
        if (ReferenceEquals(_pending, this)) _pending = null;
        lock (SaveGate)
        {
            try
            {
                var temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(this, Options));
                File.Move(temp, FilePath, overwrite: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException) { }
        }
    }

    private static readonly object SaveGate = new();
    private static Settings? _pending;
    private static Avalonia.Threading.DispatcherTimer? _saveTimer;
}

/// <summary>What comes back on returning to a band and mode. Enums as numbers.</summary>
/// <summary>One Mem button: a frequency and its mode.</summary>
public sealed record MemorySlot(long Hz, int Mode);

public sealed record ModeMemory(
    long Hz, int FilterLowHz, int FilterHighHz,
    bool AgcAuto, int AgcMode, double AgcTopDb, double AgcFixedDb,
    double DrivePct, double TunePct, double MicGainDb, int NrMode, int NbMode);

/// <summary>One voice keyer button: its label and the recording's file name
/// in the recordings folder (null when nothing is assigned).</summary>
public sealed class VoiceKeyerSetting
{
    public string? Label { get; set; }
    public string? File { get; set; }
}
