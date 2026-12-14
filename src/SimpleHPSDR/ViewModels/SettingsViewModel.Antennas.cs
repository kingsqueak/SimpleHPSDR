using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SimpleHPSDR.Contracts;

namespace SimpleHPSDR.ViewModels;

/// <summary>One band's antenna routing: TX port, RX port, RX aux input, and
/// whether the band's RX antenna is the Rx2 jack instead (the app's own
/// per-band list; the relay choice is kept underneath for the other slices).</summary>
public sealed partial class AntennaRow(AntennaBandDto dto, bool onJack = false) : ObservableObject
{
    public const string Rx2 = "Rx2";

    [ObservableProperty] private string _txAnt = dto.TxAnt;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(RxChoice))] private string _rxAnt = dto.RxAnt;
    [ObservableProperty] private string _rxAux = dto.RxAux;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(RxChoice))] private bool _onJack = onJack;

    /// <summary>What the RX box shows: Ant1 to Ant3, or Rx2.</summary>
    public string RxChoice
    {
        get => OnJack ? Rx2 : RxAnt;
        set
        {
            if (string.IsNullOrEmpty(value)) return;   // a ComboBox clears its selection while its list changes
            if (value == Rx2) OnJack = true;
            else (OnJack, RxAnt) = (false, value);
        }
    }

    public string Band { get; } = dto.Band;
    public string Label => Band == "Xvtr" ? "Transverters" : Band;
    public AntennaBandDto Loaded { get; set; } = dto;
    public bool LoadedOnJack { get; set; } = onJack;
    public bool Changed => TxAnt != Loaded.TxAnt || RxAnt != Loaded.RxAnt || RxAux != Loaded.RxAux;
    public bool JackChanged => OnJack != LoadedOnJack;
}

/// <summary>Configuration > Antennas: the engine's per-band antenna relays.</summary>
public sealed partial class SettingsViewModel
{
    public ObservableCollection<AntennaRow> Antennas { get; } = [];
    public string[] AntennaPorts { get; } = ["Ant1", "Ant2", "Ant3"];
    /// <summary>The radio has an Rx2 jack (two ADCs): RX ANTENNA offers Rx2 as well.</summary>
    public bool HasRx2Jack { get; init; }
    public string[] RxAntennaChoices => HasRx2Jack ? [.. AntennaPorts, AntennaRow.Rx2] : AntennaPorts;
    /// <summary>The RX box works with relays to switch, or with an Rx2 jack to choose.</summary>
    public bool CanChooseRx => HasRxRelays || HasRx2Jack;
    /// <summary>A band was put on, or taken off, the Rx2 jack: the main window moves A1 now.</summary>
    public Action? RxJackBandsChanged { get; init; }
    // The Rx2-jack bands as they were when the window opened, for Undo.
    private List<string>? _origJackBands;
    public ObservableCollection<string> RxAuxInputs { get; } = [];
    [ObservableProperty] private bool _hasTxRelays;
    [ObservableProperty] private bool _hasRxRelays;
    [ObservableProperty] private bool _hasRxAux;

    private void PopulateAntennas(AntennaSettingsDto a)
    {
        HasTxRelays = a.HasTxAntennaRelays;
        HasRxRelays = a.HasRxAntennaRelays;
        RxAuxInputs.Clear();
        RxAuxInputs.Add("None");
        foreach (var x in a.AvailableRxAux ?? []) RxAuxInputs.Add(x);
        HasRxAux = RxAuxInputs.Count > 1;
        Antennas.Clear();
        var now = AppSettings?.RxOnRx2JackBands ?? [];
        _origJackBands ??= [.. now];
        OnPropertyChanged(nameof(CanChooseRx));
        foreach (var b in a.Bands)
            // Shown as when the window opened (Undo repopulates), compared against what is saved now.
            Antennas.Add(Watch(new AntennaRow(b, HasRx2Jack && _origJackBands.Contains(b.Band))
                { LoadedOnJack = HasRx2Jack && now.Contains(b.Band) }, Group.Antennas));
    }

    // One PUT per band that changed; the engine defers a relay change made
    // while keyed to the unkey.
    private async Task ApplyAntennasAsync()
    {
        foreach (var row in Antennas.Where(r => r.Changed).ToList())
        {
            var req = new AntennaSetRequest(row.Band, row.TxAnt, row.RxAnt, row.RxAux);
            await _client.SetAntennaAsync(req);
            row.Loaded = new AntennaBandDto(row.Band, row.TxAnt, row.RxAnt, row.RxAux);
        }
        // The Rx2-jack bands are the app's own setting.
        var jack = Antennas.Where(r => r.JackChanged).ToList();
        if (jack.Count == 0 || AppSettings is not { } app) return;
        foreach (var row in jack)
        {
            if (row.OnJack && !app.RxOnRx2JackBands.Contains(row.Band)) app.RxOnRx2JackBands.Add(row.Band);
            else if (!row.OnJack) app.RxOnRx2JackBands.Remove(row.Band);
            row.LoadedOnJack = row.OnJack;
        }
        app.Save();
        RxJackBandsChanged?.Invoke();
    }
}
