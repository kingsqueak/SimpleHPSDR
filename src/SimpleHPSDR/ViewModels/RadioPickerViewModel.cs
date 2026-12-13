using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleHPSDR.Engine;
using SimpleHPSDR.Contracts;

namespace SimpleHPSDR.ViewModels;

/// <summary>How the engine reaches a radio: HPSDR Protocol 1 or 2 over the
/// network, or a receiver on USB (SDRplay) that the engine opens itself.</summary>
public enum RadioKind { P1, P2, Usb }

/// <param name="Ip">The radio's address; for a USB receiver "usb:" and its serial,
/// as the engine lists it.</param>
/// <param name="Ddcs">Protocol 2: the receivers (DDCs) the radio's discovery
/// reply says it has, PureSignal's included; null when not known (typed IP).</param>
/// <param name="Serial">USB: the receiver's serial number.</param>
/// <param name="Family">USB: the kind of receiver ("SDRplay").</param>
/// <param name="Antenna">USB: the antenna input to open it on; null for its first.</param>
public sealed record RadioChoice(string Ip, RadioKind Kind, byte? BoardId, string? Mac, string Label, bool TakeOver = false,
    int? Ddcs = null, string? Serial = null, string? Family = null, string? Antenna = null)
{
    public bool Protocol2 => Kind == RadioKind.P2;
    public bool Usb => Kind == RadioKind.Usb;
}

/// <summary>The radios that share the OrionMkII board ID and can't be told
/// apart on the network. Calibration, PA and PureSignal defaults depend on it.</summary>
public static class RadioModels
{
    public const string BoardName = "OrionMkII";
    /// <summary>Sent with a typed address. The ID means OrionMkII on both
    /// protocols; a discovered radio may report another on Protocol 2.</summary>
    public const byte OrionBoardId = 0x0A;
    public static string[] Names { get; } =
        ["ANAN-G2", "ANAN-G2-1K", "ANAN-7000DLE", "ANAN-8000DLE", "Orion MkII", "Anvelina Pro3", "Red Pitaya"];

    // The list's order is the engine's, and the names here are for people.
    public static int IndexOf(string engineName) =>
        Enum.TryParse<OrionMkIIVariant>(engineName, out var v) ? (int)v : 0;
}

public sealed class RadioEntry(RadioInfo info)
{
    public RadioInfo Info { get; } = info;
    public RadioKind Kind => Detail("protocol") switch
    {
        "P2" => RadioKind.P2,
        "USB" => RadioKind.Usb,
        _ => RadioKind.P1,
    };
    public bool Protocol2 => Kind == RadioKind.P2;
    public bool Usb => Kind == RadioKind.Usb;
    /// <summary>The board, or the model when the engine knows better (a Brick
    /// reports itself as a plain Hermes or Angelia).</summary>
    public string Name => Detail("model") ?? Info.BoardId;
    public string Title => $"{Name}  ·  " + Kind switch
    {
        RadioKind.P2 => "Protocol 2",
        RadioKind.Usb => $"{Detail("family") ?? "USB"} on USB",
        _ => "Protocol 1",
    };
    public string Subtitle
    {
        get
        {
            if (Usb)
                return $"serial {Serial}   receive only" + (Detail("connectedHere") == "true" ? "   connected here" : "");
            var rx = Detail("numReceivers");
            return $"{Info.IpAddress}   firmware {Info.FirmwareVersion}" + (rx is null ? "" : $"   {rx} receivers");
        }
    }
    public string? Serial => Detail("serial");
    /// <summary>USB: the receiver's antenna inputs, empty when it has only one.</summary>
    public string[] Antennas =>
        Detail("antennas") is { Length: > 0 } a ? a.Split('|', StringSplitOptions.RemoveEmptyEntries) : [];
    public string Mac => Info.MacAddress;
    public bool Busy => Info.Busy;
    public byte? RawBoardId =>
        Detail("rawBoardId") is { } s && s.StartsWith("0x") ? Convert.ToByte(s[2..], 16) : null;

    private string? Detail(string key) => Info.Details?.GetValueOrDefault(key);

    public RadioChoice ToChoice(string? antenna = null) => Usb
        ? new(Info.IpAddress, RadioKind.Usb, null, null, $"{Name} {Serial}",
            Serial: Serial, Family: Detail("family"),
            Antenna: antenna is not null && Antennas.Contains(antenna) ? antenna : null)
        : new(Info.IpAddress, Kind, RawBoardId, Mac, $"{Name} {Info.IpAddress}",
            Ddcs: Protocol2 && int.TryParse(Detail("numReceivers"), out int n) && n > 0 ? n : null);
}

public sealed partial class RadioPickerViewModel : ObservableObject
{
    private readonly StationClient _client;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    [NotifyCanExecuteChangedFor(nameof(TakeOverCommand))]
    [NotifyPropertyChangedFor(nameof(SelectedBusy))]
    [NotifyPropertyChangedFor(nameof(ShowTakeOver))]
    [NotifyPropertyChangedFor(nameof(BusyText))]
    [NotifyCanExecuteChangedFor(nameof(FirmwareCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddressCommand))]
    [NotifyPropertyChangedFor(nameof(ShowModel))]
    [NotifyPropertyChangedFor(nameof(ShowAntenna))]
    [NotifyPropertyChangedFor(nameof(AntennaChoices))]
    private RadioEntry? _selected;
    /// <summary>USB: the antenna input chosen for the selected receiver.</summary>
    [ObservableProperty] private string? _antenna;
    [ObservableProperty] private bool _searching;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    [NotifyPropertyChangedFor(nameof(ShowModel))] [NotifyPropertyChangedFor(nameof(ModelChoices))]
    private string _manualIp = "";
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(AddressCommand))] private int _modelIndex = -1;
    [ObservableProperty] private bool _manualP2 = true;
    [ObservableProperty] private bool _autoConnect;
    [ObservableProperty] private bool _firewallBlocked;
    [ObservableProperty] private bool _noRadios;
    /// <summary>What stands in the way of a USB receiver being listed: SDRplay's service not
    /// answering, or (with nothing found at all) its API not installed. Null otherwise.</summary>
    [ObservableProperty] private string? _usbNote;
    private bool _firewallHelpShown;

    public ObservableCollection<RadioEntry> Radios { get; } = [];
    public bool SelectedBusy => Selected is { Busy: true };
    public bool ShowTakeOver => Selected is { Busy: true, Usb: false };
    public string BusyText => Selected is { Usb: true }
        ? "Another program has this receiver open. Close it there (SDRplay's service lends a receiver to one program at a time), then Search again."
        : "Another program is controlling this radio. Take over stops it there, including any transmission in progress.";
    private bool Manual => System.Net.IPAddress.TryParse(ManualIp.Trim(), out _);
    private const string OtherRadio = "Other radio";

    /// <summary>A typed address may be any radio, so it also offers "Other".</summary>
    public string[] ModelChoices => Manual ? [.. RadioModels.Names, OtherRadio] : RadioModels.Names;
    public bool ShowModel => Manual || Selected?.Info.BoardId.ToString() == RadioModels.BoardName;
    private int _engineModel;
    public event Action<RadioChoice?>? Done;
    /// <summary>Set by the window: shows the firmware window.</summary>
    public Func<FirmwareViewModel, Task>? ShowFirmware { get; set; }
    /// <summary>Set by the window: shows the radio's network address window.</summary>
    public Func<RadioAddressViewModel, Task>? ShowAddress { get; set; }
    /// <summary>Set by the window once it's open: shows the ports and protocols.</summary>
    public Func<Task>? ShowNetworkHelp { get; set; }

    public RadioPickerViewModel(StationClient client, bool autoConnect,
        IReadOnlyDictionary<string, string>? usbAntennas = null)
    {
        _client = client;
        _autoConnect = autoConnect;
        _usbAntennas = usbAntennas ?? new Dictionary<string, string>();
    }

    private readonly IReadOnlyDictionary<string, string> _usbAntennas;
    public bool ShowAntenna => Selected is { Usb: true, Antennas.Length: > 1 };
    public string[] AntennaChoices => Selected?.Antennas ?? [];

    // The input this receiver was last opened on, or its first.
    partial void OnSelectedChanged(RadioEntry? value) =>
        Antenna = value is { Usb: true, Serial: { } serial, Antennas: { Length: > 0 } list }
            ? _usbAntennas.TryGetValue(serial, out var a) && list.Contains(a) ? a : list[0]
            : null;

    [RelayCommand]
    public async Task RefreshAsync()
    {
        Searching = true;
        try
        {
            _engineModel = RadioModels.IndexOf((await _client.GetRadioVariantAsync()).Variant);
            ModelIndex = _engineModel;
        }
        catch (Exception) { }
        Status = "Searching the network…";
        bool blocked = false;
        try
        {
            var found = await _client.DiscoverAsync();
            Radios.Clear();
            foreach (var r in found) Radios.Add(new RadioEntry(r));
            Selected = Radios.FirstOrDefault(r => !r.Busy) ?? Radios.FirstOrDefault();
            Status = Radios.Count switch
            {
                0 => "No radios found. Check the radio is on and on this network, or enter its address.",
                1 => "Found 1 radio.",
                var n => $"Found {n} radios.",
            };
            blocked = await CheckFirewallAsync();
            await CheckUsbAsync();
        }
        catch (Exception ex)
        {
            Status = $"Discovery failed: {ex.Message}";
        }
        finally
        {
            Searching = false;
        }
        // Once per visit, so Search again doesn't keep throwing it up.
        if (blocked && !_firewallHelpShown && ShowNetworkHelp is { } show)
        {
            _firewallHelpShown = true;
            await show();
        }
    }

    private async Task CheckUsbAsync()
    {
        UsbNote = null;
        try
        {
            var usb = await _client.GetUsbDiscoveryAsync();
            if (!usb.Enabled) return;
            if (usb.Error is { Length: > 0 } error)
                UsbNote = $"USB receivers: {error}";
            else if (!usb.SdrPlayInstalled && Radios.Count == 0)
                UsbNote = "For an SDRplay receiver (RSP) on USB, install SDRplay's API 3.15 or later from sdrplay.com/api, then Search again.";
        }
        catch (Exception) { }   // an engine without the route: nothing to say
    }

    // Windows drops the radio's packets until a rule names the engine. The
    // engine asks for it once on first start; if that was declined it never
    // asks again, and all anyone sees is an empty list.
    private async Task<bool> CheckFirewallAsync()
    {
        FirewallBlocked = false;
        NoRadios = Radios.Count == 0;
        if (Radios.Count > 0) return false;
        try
        {
            var firewall = await _client.GetFirewallAsync();
            if (firewall.Missing)
            {
                FirewallBlocked = true;
                Status = "No radios found. Windows Firewall may be blocking the radio.";
            }
            else if (firewall.OwnedElsewhere)
                Status = "No radios found. Windows Firewall may be blocking the radio.";
            else
                return false;
            return true;
        }
        catch (Exception) { }
        return false;
    }

    [RelayCommand]
    private Task OpenNetworkHelpAsync() => ShowNetworkHelp?.Invoke() ?? Task.CompletedTask;

    [RelayCommand]
    private async Task AllowFirewallAsync()
    {
        Status = "Waiting for Windows to approve the firewall rule…";
        try
        {
            await _client.AllowFirewallAsync();
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Status = $"The firewall rule wasn't added: {ex.Message}";
        }
    }

    private bool CanConnect() =>
        Selected is { Busy: false } || System.Net.IPAddress.TryParse(ManualIp.Trim(), out _);

    /// <summary>Tell the engine which radio it is. False for "Other radio".</summary>
    private async Task<bool> SaveModelAsync()
    {
        if (ModelIndex < 0 || ModelIndex >= RadioModels.Names.Length) return false;
        if (ModelIndex != _engineModel)
            await _client.SetRadioVariantAsync((OrionMkIIVariant)ModelIndex);
        return true;
    }

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private async Task ConnectAsync()
    {
        try
        {
            if (Manual)
            {
                bool orion = await SaveModelAsync();
                Done?.Invoke(new RadioChoice(ManualIp.Trim(), ManualP2 ? RadioKind.P2 : RadioKind.P1, orion ? RadioModels.OrionBoardId : null, null, ManualIp.Trim()));
            }
            else if (Selected is { Busy: false } s)
            {
                if (ShowModel) await SaveModelAsync();
                Done?.Invoke(s.ToChoice(Antenna));
            }
        }
        catch (Exception ex)
        {
            Status = $"Could not set the radio model: {ex.Message}";
        }
    }

    /// <summary>A USB receiver another program has open can't be taken from here.</summary>
    private bool CanTakeOver() => Selected is { Busy: true, Usb: false };

    [RelayCommand(CanExecute = nameof(CanTakeOver))]
    private async Task TakeOverAsync()
    {
        if (Selected is not { Busy: true, Usb: false } s) return;
        try
        {
            if (ShowModel) await SaveModelAsync();
            Done?.Invoke(s.ToChoice() with { TakeOver = true });
        }
        catch (Exception ex)
        {
            Status = $"Could not set the radio model: {ex.Message}";
        }
    }

    private bool CanFirmware() => Selected is { Protocol2: true, Busy: false };

    /// <summary>Protocol 2 radios only, and not one another program is using.</summary>
    [RelayCommand(CanExecute = nameof(CanFirmware))]
    private async Task FirmwareAsync()
    {
        if (Selected is { } s && ShowFirmware is { } show) await show(new FirmwareViewModel(s));
    }

    /// <summary>Not for a radio in use, and not a G2 (chosen as the model, or
    /// reached on this computer): its address is its Pi's own setting.</summary>
    private bool CanAddress() =>
        Selected is { Busy: false, Usb: false } s && s.Info.IpAddress != "127.0.0.1" &&
        !(s.Info.BoardId == RadioModels.BoardName && ModelIndex is 0 or 1);

    [RelayCommand(CanExecute = nameof(CanAddress))]
    private async Task AddressAsync()
    {
        if (Selected is not { } s || ShowAddress is not { } show) return;
        await show(new RadioAddressViewModel(s, () => _client.DiscoverAsync()));
        await RefreshAsync();
    }

    [RelayCommand]
    private void Cancel() => Done?.Invoke(null);
}
