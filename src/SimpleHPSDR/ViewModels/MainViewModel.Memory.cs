using SimpleHPSDR.Contracts;

namespace SimpleHPSDR.ViewModels;

/// <summary>Band and mode memory. Each pair, such as 40 m DIGU, keeps its own
/// frequency, filter, AGC, NR and NB. Mic gain is not part of it, nor are drive
/// and tune: the engine keeps those per band, once with the amp on and once with
/// it off, and recalls them itself (the state poll shows them). The settings are
/// saved on leaving a pair and come back on returning; a pair not used yet
/// keeps what's set now. Choosing a band goes to the mode last used there, at
/// its frequency. Choosing a mode leaves the dial alone, as on a radio.
/// Nothing changes while transmitting.</summary>
public sealed partial class MainViewModel
{
    private string MemoryKey(string band, RxMode mode) => $"{band}|{mode}";

    private static string BandOf(long hz) => SimpleHPSDR.Band.Find(hz)?.Name ?? "GEN";

    private void RememberBandMode()
    {
        if (!IsConnected || IsTransmitting) return;
        string band = BandOf(VfoHz);
        var nr = NoiseReductions.FirstOrDefault(c => c.IsSelected)?.Value as NrMode? ?? NrMode.Off;
        var nb = NoiseBlankers.FirstOrDefault(c => c.IsSelected)?.Value as Blanker? ?? Blanker.Off;
        var (saveLow, saveHigh) = CwFilterToSaved(Mode, FilterLowHz, FilterHighHz);
        _settings.ModeMemories[MemoryKey(band, Mode)] = new ModeMemory(
            VfoHz, saveLow, saveHigh, AgcAuto, (int)_agcMode, AgcTopDb, AgcFixedGainDb,
            DrivePct, TunePct, MicGainDb, (int)nr, (int)nb);
        _settings.BandLastMode[band] = (int)Mode;
        _settings.Save();
    }

    private async Task SelectBandAsync(Band band)
    {
        if (!IsConnected) return;
        if (IsTransmitting)
        {
            Status = "Unkey before changing band.";
            return;
        }
        if (VfoLocked)
        {
            Status = "VFO is locked.";
            return;
        }
        RememberBandMode();
        if (band.Transverter) await Try(() => _client!.SelectTransverterBandAsync(band.XvtrId));
        var mode = _settings.BandLastMode.TryGetValue(band.Name, out int last) ? (RxMode)last
            : Mode is RxMode.LSB or RxMode.USB ? (band.DefaultHz < 10_000_000 ? RxMode.LSB : RxMode.USB)
            : Mode;
        var memory = _settings.ModeMemories.GetValueOrDefault(MemoryKey(band.Name, mode));
        TuneTo(memory is { } m && band.Contains(m.Hz) ? m.Hz
            : _settings.BandMemory.TryGetValue(band.Name, out long hz) && band.Contains(hz) ? hz
            : band.DefaultHz);
        if (mode != Mode) await ChangeModeAsync(mode);
        await RecallAsync(memory);
    }

    private async Task SelectModeAsync(RxMode mode)
    {
        if (!IsConnected) return;
        if (IsTransmitting)
        {
            Status = "Unkey before changing mode.";
            return;
        }
        RememberBandMode();
        if (mode == RxMode.FreeDv && !await PrepareFreeDvAsync()) return;
        await ChangeModeAsync(mode);
        var memory = _settings.ModeMemories.GetValueOrDefault(MemoryKey(BandOf(VfoHz), mode));
        await RecallAsync(memory);
    }

    private async Task RecallAsync(ModeMemory? m)
    {
        if (m is null || IsTransmitting) return;
        var (low, high) = CwFilterFromSaved(Mode, m.FilterLowHz, m.FilterHighHz);
        await ApplyFilterAsync(low, high);
        // Drive and tune are the engine's (per band and amp state); the stored
        // values stay in the record for old files but aren't sent.
        // Mic gain is one setting for the station, not part of a band and mode
        // (users, 0.10.6). The stored value stays in the record for old files.
        if ((NrMode)m.NrMode != NoiseReductions.FirstOrDefault(c => c.IsSelected)?.Value as NrMode?)
            await SelectNrAsync((NrMode)m.NrMode);
        if ((Blanker)m.NbMode != NoiseBlankers.FirstOrDefault(c => c.IsSelected)?.Value as Blanker?)
            await SelectNbAsync((Blanker)m.NbMode);
        await Try(async () =>
        {
            var mode = (AgcMode)m.AgcMode;
            var agc = new AgcConfig(mode, FixedGainDb: m.AgcFixedDb);
            // Setting AGC-T turns auto AGC off, so it goes first.
            if (ActiveRx == 0)
            {
                if (mode != AgcMode.Fixed) await _client!.SetAgcGainAsync(m.AgcTopDb);
                await _client!.SetAgcAsync(agc);
                await _client!.SetAutoAgcAsync(m.AgcAuto);
            }
            else
            {
                await _client!.SetReceiverAsync(ActiveRx, new ReceiverSetRequest(
                    Agc: agc, AgcTopDb: mode != AgcMode.Fixed ? m.AgcTopDb : null, AutoAgcEnabled: m.AgcAuto));
            }
            NoteAgcSent(ActiveRx, agc: agc, topDb: mode != AgcMode.Fixed ? m.AgcTopDb : null, auto: m.AgcAuto);
            var s = await _client.GetStateAsync();
            UpdateAgc(RxSettingsOf(s, ActiveRx));
        });
    }
}
