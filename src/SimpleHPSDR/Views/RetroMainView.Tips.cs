using Avalonia.Controls;
using SimpleHPSDR.Controls.Retro;

namespace SimpleHPSDR.Views;

/// <summary>
/// The retro panel's tooltips (step 6 of the retro view plan): every key, knob
/// and lamp says which SimpleHPSDR function is behind it. The controls the app
/// has no counterpart for still turn and click, and say so here.
/// </summary>
public partial class RetroMainView
{
    /// <summary>Longer than the app's usual delay: the pointer rests on a knob while it is turned.</summary>
    private const int TipDelayMs = 700;

    private const string HowToTurn = "\nTurn with the wheel, by dragging up or down, or with the arrow keys.";

    private static void Tip(Control control, string text)
    {
        ToolTip.SetTip(control, control is RetroKnob ? text + HowToTurn : text);
        ToolTip.SetShowDelay(control, TipDelayMs);
        control.IsHitTestVisible = true;   // the lamps take no input otherwise
    }

    private static void NotWired(Control control, string name, string why) =>
        Tip(control, $"{name}: not connected. {why}");

    private void SetTips()
    {
        // ---- upper left ----
        Tip(PowerKey, "POWER: choose a radio and connect.\nWhile connected, hold it for a second to disconnect and choose another.");
        Tip(AttSwitch, "ATT: the attenuator, 0, 6, 12 or 18 dB. A step above 0 turns the preamp off."
            + " On a USB receiver, its LNA step instead: from the most gain to the least (turns Auto LNA off).");
        Tip(VoxKey, "VOX: voice-operated transmit on or off.");
        Tip(BreakInKey, "FULL/SEMI: CW break-in on or off. (The hang time is in the CW panel.)");
        Tip(MoniKey, "MONI: hear your own audio while transmitting (TX Mon). Off turns both monitor switches off.");
        Tip(DimKey, "DIM: dims this panel's display. Nothing on the radio changes.");

        // ---- under the display ----
        Tip(OnAirLamp, "ON AIR: lit while transmitting (MOX or the tune carrier).");
        Tip(AtTuneLamp, "AT TUNE: lit while the tune carrier is on.");
        Tip(AipLamp, "AIP: lit while the preamp is off.");
        Tip(SubLamp, "SUB: lit while the second slice is on.");
        Tip(ScopeKey, "SCOPE: shows or hides the panadapter above the panel. (Not on the original radio.)");

        // ---- upper right ----
        Tip(SqlKnob, "SQL (outer): squelch level. Fully anticlockwise is squelch off.");
        NotWired(NotchKnob, "NOTCH (inner)", "SimpleHPSDR places its notches on the panadapter; the NOTCH key is the automatic notch.");
        Tip(PitchKnob, "PITCH (outer): CW pitch (sidetone), 200 to 1200 Hz.");
        Tip(SubAfKnob, "SUB AF (inner): the SUB receiver's own volume trim.");
        Tip(RitKey, "RIT: receive offset on or off. The RIT/XIT knob sets it.");
        Tip(XitKey, "XIT: transmit offset on or off. The RIT/XIT knob sets it.");
        Tip(ClearKey, "CLEAR: sets the RIT and XIT offsets back to zero.");
        Tip(NotchKey, "NOTCH: the automatic notch filter (ANF) on or off.");
        NotWired(AfVbtKey, "AF VBT", "SimpleHPSDR has one filter; IF VBT and SSB SLOPE TUNE set it.");

        // ---- lower left ----
        Tip(SendKey, "REC/SEND: transmit (MOX) on or off. While anything is on the air, it unkeys everything.");
        Tip(ThruAutoKey, "THRU/AUTO: diversity on or off, on a radio with two receive inputs: the main antenna and the Rx2 jack"
            + " combined on RX1, to null noise or an interfering signal. Right-click (or hold) for the phase and gain tool."
            + "\n(On the original radio this key is the antenna tuner's.)");
        Tip(AtTuneKey, "AT TUNE: the tune carrier on or off. While it is on, PWR sets the tune level.");
        Tip(AgcSwitch, "AGC (outer): OFF is fixed gain, AUTO is automatic AGC; FAST, MID and SLOW are manual at that speed.");
        Tip(KeySpeedKnob, "KEY SPEED (inner): CW keyer speed, 5 to 50 WPM.");
        NotWired(SubNbKnob, "SUB NB level (outer)", "NB LEVEL sets the one threshold both blankers share.");
        Tip(NbLevelKnob, "NB LEVEL (inner): the noise blanker threshold. Clockwise blanks more.");
        Tip(AipKey, "AIP: switches the preamp. Lit means the preamp is off; turning the preamp on sets ATT to 0.");
        Tip(ProcKey, "PROC: the speech compressor on or off.");
        Tip(Nb1Key, "NB 1: noise blanker 1 on or off.");
        Tip(Nb2Key, "NB 2: noise blanker 2 on or off.");
        NotWired(ProcOutKnob, "PROCESSOR OUT (outer)", "SimpleHPSDR's compressor has no separate output level here.");
        Tip(ProcInKnob, "PROCESSOR IN (inner): compressor gain. (The rest is in Config > TX Audio.)");
        Tip(PwrKnob, "PWR (outer): transmit drive. While the tune carrier is on, it sets the tune level instead.");
        Tip(MicKnob, "MIC (inner): microphone gain, -20 to 40 dB.");

        // ---- meter, filter, mode ----
        Tip(MeterSwrKey, "METER SWR/COMP: the middle meter row on transmit shows SWR; press again for compression.");
        Tip(MeterAlcKey, "METER ALC: the middle meter row on transmit shows ALC. (The radio gives no Ic reading.)");
        Tip(FineKey, "FINE: the main knob tunes 1 Hz a click.");
        Tip(FLockKey, "F.LOCK: locks the VFO.");
        Tip(Filter883Key, "FILTER 8.83: one filter preset wider. The width shows under 8.83 on the display.");
        Tip(Filter455Key, "FILTER 455: one filter preset narrower. The preset (F1 to F5, or VAR) shows under 455.");
        Tip(LsbKey, "LSB");
        Tip(UsbKey, "USB");
        Tip(CwKey, "CW: upper sideband CW (CWU); press again for CWL.");
        Tip(FskKey, "FSK: digital upper (DIGU); press again for DIGL. (SimpleHPSDR has no RTTY mode.)");
        Tip(AmKey, "AM; press again for synchronous AM (SAM).");
        Tip(FmKey, "FM");
        Tip(VoiceKey, "VOICE: plays voice keyer message 1 on the air (it transmits). Press again to stop.");
        Tip(QuickInKey, "QUICK MEMO M.IN: saves this frequency to the band stack.");
        Tip(QuickRecallKey, "QUICK MEMO MR: recalls this band's saved frequencies in turn, newest first.");
        NotWired(CarKnob, "CAR", "SimpleHPSDR has no carrier level control.");
        Tip(MoniKnob, "MONI: monitor level.");
        Tip(VoxDelayKnob, "VOX DELAY: how long VOX holds transmit after you stop speaking.");
        NotWired(AntiVoxKnob, "ANTI", "SimpleHPSDR has no anti-VOX.");
        Tip(VoxGainKnob, "VOX GAIN: VOX sensitivity. Clockwise triggers on quieter speech.");

        // ---- tuning and the function keys ----
        Tip(MainDial, "Main tuning: tunes the slice in use by the tuning step (1 Hz a click with FINE).");
        NotWired(TfSetKey, "TF-SET", "On the radio it listens on the transmit frequency while held.");
        Tip(MenuKey, "MENU: opens Config.");
        Tip(RxAKey, "RX A: receive on slice A.");
        Tip(TxAKey, "TX A: transmit on slice A. (It selects only; nothing is keyed.)");
        Tip(RxBKey, "RX B: receive on slice B, turning it on (on this frequency) if it is off.");
        Tip(TxBKey, "TX B: transmit on slice B, turning it on if it is off. With RX on A, that is split.");
        Tip(RxMKey, "RX M.CH: memory mode, where the M.CH knob steps through the stored memories. Press again for the VFO.");
        NotWired(TxMKey, "TX M.CH", "SimpleHPSDR transmits on a slice, not on a memory.");
        Tip(ABKey, "A=B: copies the slice in use (frequency, mode, filter) to the other one.");
        Tip(SwapKey, "RX↔SUB: swaps the two slices. Needs the SUB receiver on.");
        Tip(MhzDownKey, "1 MHz down.");
        Tip(MhzUpKey, "1 MHz up.");

        // ---- TX VFO / SUB keys, band keys, memory ----
        NotWired(TfWKey, "TF-W", "SimpleHPSDR has no transmit-frequency watch.");
        Tip(SubKey, "SUB: the second slice (the SUB receiver) on or off.");
        NotWired(MsKey, "M/S", "SimpleHPSDR has no main/sub swap of this kind; RX↔SUB swaps the slices.");
        (RetroButton Key, string Mhz, string Band)[] bands =
        [
            (Band1Key, "1.8", "160 m"), (Band2Key, "3.5", "80 m"), (Band3Key, "7", "40 m"), (Band4Key, "10", "30 m"),
            (Band5Key, "14", "20 m"), (Band6Key, "18", "17 m"), (Band7Key, "21", "15 m"), (Band8Key, "24.5", "12 m"),
            (Band9Key, "28", "10 m"),
        ];
        foreach (var (key, mhz, band) in bands)
            Tip(key, $"{mhz} MHz: {band}, back where you last were on it. During direct entry: the digit {key.Label}.");
        Tip(Band0Key, "29 MHz: the top of 10 m. During direct entry: the digit 0.");
        Tip(ClrKey, "CLR: cancels direct entry, or a memory store.");
        Tip(EntKey, "ENT: starts direct frequency entry. Key the digits (MHz below 100, kHz above), then ENT again.");
        Tip(MemInKey, "MEMORY M.IN: press once and choose a memory with the M.CH knob, press again to store. CLR cancels.");
        Tip(MemToVfoKey, "M▸VFO: recalls the selected memory. In memory mode: back to the VFO on the memory's frequency.");
        NotWired(ScanKey, "SCAN", "SimpleHPSDR has no scan.");

        // ---- right ----
        Tip(SubTuneKnob, "TX VFO/SUB: tunes the SUB receiver (the slice on the display's SUB row).");
        Tip(RitKnob, "RIT/XIT: moves whichever of RIT and XIT is on.");
        Tip(RfKnob, "RF (outer): the AGC threshold (AGC-T), the nearest thing SimpleHPSDR has to RF gain.");
        Tip(AfKnob, "AF (inner): volume.");
        Tip(ChannelKnob, "M.CH/VFO.CH: tunes in 10 kHz steps. In memory mode it steps through the stored memories.");
        NotWired(AfVbtKnob, "AF VBT (outer)", "SimpleHPSDR has one filter; IF VBT and SSB SLOPE TUNE set it.");
        Tip(IfVbtKnob, "IF VBT (inner): the filter's width, both edges moving towards or away from the middle.");
        Tip(LowCutKnob, "SSB SLOPE TUNE LOW (outer): the filter's low cut. (AM and FM have none.)");
        Tip(HighCutKnob, "SSB SLOPE TUNE HIGH (inner): the filter's high cut.");
    }
}
