using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleHPSDR.Engine;
using SimpleHPSDR.Contracts;

namespace SimpleHPSDR.ViewModels;

/// <summary>How the engine reaches a radio: HPSDR Protocol 1 or 2 over the
/// network, or a receiver the engine opens itself (SDRplay or RTL-SDR on USB, or an
/// RTL-SDR on an rtl_tcp server, which counts as "USB" here: the same path in the engine).</summary>
public enum RadioKind { P1, P2, Usb }

/// <param name="Ip">The radio's address; for a USB receiver "usb:" and its serial,
/// as the engine lists it.</param>
/// <param name="Ddcs">Protocol 2: the receivers (DDCs) the radio's discovery
/// reply says it has, PureSignal's included; null when not known (typed IP).</param>
/// <param name="Serial">USB: the receiver's serial number.</param>
/// <param name="Family">USB: the kind of receiver ("SDRplay", "RTL-SDR", "rtl_tcp").</param>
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
        RadioKind.Usb when RtlTcp => "on the network",
        RadioKind.Usb => $"{Detail("family") ?? "USB"} on USB",
        _ => "Protocol 1",
    };
    /// <summary>An RTL-SDR served by rtl_tcp on another computer: its "serial" is the server's address.</summary>
    public bool RtlTcp => Usb && Detail("family") == RtlTcpAddress.Family;
    public string Subtitle
    {
        get
        {
            if (Usb)
                return (RtlTcp ? $"{Serial}   receive only" : $"serial {Serial}   receive only")
                    + (Detail("connectedHere") == "true" ? "   connected here" : "");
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
        Detail("rawBoardId") is { } s && s.StartsWith("0x")
        && byte.TryParse(s[2..], System.Globalization.NumberStyles.AllowHexSpecifier, null, out byte id) ? id : null;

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
    [NotifyCanExecuteChangedFor(nameof(ForgetCommand))]
    [NotifyPropertyChangedFor(nameof(ShowForget))]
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
    /// <summary>The typed address is an rtl_tcp server (an RTL-SDR on another computer), "host" or "host:port".</summary>
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    [NotifyPropertyChangedFor(nameof(ShowModel))] [NotifyPropertyChangedFor(nameof(ModelChoices))]
    [NotifyPropertyChangedFor(nameof(ManualPlaceholder))]
    private bool _manualRtlTcp;
    public string ManualPlaceholder => ManualRtlTcp ? "pi.local:1234" : "192.168.1.20";
    [ObservableProperty] private bool _autoConnect;
    [ObservableProperty] private bool _firewallBlocked;
    [ObservableProperty] private bool _noRadios;
    /// <summary>What stands in the way of a USB receiver being listed: SDRplay's service not
    /// answering, or (with nothing found at all) its API not installed. Null otherwise.</summary>
    [ObservableProperty] private string? _usbNote;
    private bool _firewallHelpShown;

    /// <summary>The RSP drivers to choose from; the row is hidden when there is only one, or the engine doesn't say.</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowRspDriver))] private string[] _rspDrivers = [];
    /// <summary>The chosen driver's name in the list. A change goes to the engine, then looks for the radios again.</summary>
    [ObservableProperty] private string? _rspDriver;
    public bool ShowRspDriver => RspDrivers.Length > 1;
    private bool _showingDriver;        // what the engine says is being shown, not a choice

    private static string DriverName(string id) => id switch { "sdrplay" => "SDRplay API", _ => id };
    private static string DriverId(string name) => name == "SDRplay API" ? "sdrplay" : name;

    private void ShowDriver(UsbDiscoveryDto usb)
    {
        _showingDriver = true;
        try
        {
            string[] names = [.. (usb.RspDriverChoices ?? []).Select(DriverName)];
            if (!names.SequenceEqual(RspDrivers)) RspDrivers = names;
            RspDriver = usb.RspDriver is { } id ? DriverName(id) : null;
        }
        finally { _showingDriver = false; }
    }

    partial void OnRspDriverChanged(string? oldValue, string? newValue)
    {
        if (!_showingDriver && newValue is not null && oldValue is not null) _ = ChangeRspDriverAsync(newValue);
    }

    private async Task ChangeRspDriverAsync(string name)
    {
        Searching = true;
        Status = "Changing the RSP driver…";
        string? refused = null;
        try { await _client.SetRspDriverAsync(DriverId(name)); }
        catch (Exception ex) { refused = ex.Message; }
        await RefreshAsync();
        if (refused is not null) UsbNote = $"The RSP driver wasn't changed: {refused}";
    }

    public ObservableCollection<RadioEntry> Radios { get; } = [];
    public bool SelectedBusy => Selected is { Busy: true };
    public bool ShowTakeOver => Selected is { Busy: true, Usb: false };
    public string BusyText => Selected switch
    {
        { Usb: true, Title: var t } when t.Contains("SDRplay") =>
            "Another program has this receiver open. Close it there (only one program at a time can use it), then Search again.",
        { Usb: true } => "Another program has this receiver open. Close it there, then Search again.",
        _ => "Another program is controlling this radio. Take over stops it there, including any transmission in progress.",
    };
    /// <summary>A typed address of an HPSDR radio (not an rtl_tcp server).</summary>
    private bool Manual => !ManualRtlTcp && ManualAddress is not null;
    // Four decimal numbers only: IPAddress.TryParse reads "010" as octal and
    // takes short forms, so the radio contacted wouldn't be the one typed.
    private string? ManualAddress => RadioAddressProgrammer.ParseDotted(ManualIp)?.ToString();
    private string? ManualRtlTcpAddress => ManualRtlTcp ? RtlTcpAddress.Normalize(ManualIp) : null;
    /// <summary>A server listed from before can be forgotten (not the one connected now).</summary>
    public bool ShowForget => Selected is { RtlTcp: true } s && !s.Busy;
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
            ShowDriver(usb);
            if (usb.Error is { Length: > 0 } error)
                UsbNote = $"USB receivers: {error}";
            else if (usb.RtlError is { Length: > 0 } rtlError)
                UsbNote = $"RTL-SDR: {rtlError}";
            else if (!usb.SdrPlayInstalled && Radios.Count == 0)
                UsbNote = "For an SDRplay receiver (RSP) on USB, install SDRplay's API 3.15 or later from sdrplay.com/api, then Search again"
                    + (ShowRspDriver ? ", or choose simplersp as the RSP driver." : ".")
                    + (OperatingSystem.IsLinux() && !usb.RtlSdrInstalled ? " For an RTL-SDR, install the librtlsdr2 (or librtlsdr0) package." : "");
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
        Selected is { Busy: false } || Manual || ManualRtlTcpAddress is not null;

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
            if (ManualRtlTcpAddress is { } address)
            {
                Done?.Invoke(new RadioChoice("usb:" + address, RadioKind.Usb, null, null, $"rtl_tcp {address}",
                    Serial: address, Family: RtlTcpAddress.Family));
            }
            else if (Manual)
            {
                bool orion = await SaveModelAsync();
                Done?.Invoke(new RadioChoice(ManualAddress!, ManualP2 ? RadioKind.P2 : RadioKind.P1, orion ? RadioModels.OrionBoardId : null, null, ManualAddress!));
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

    private bool CanForget() => ShowForget;

    /// <summary>Take an rtl_tcp server off the list, with the settings saved for it.</summary>
    [RelayCommand(CanExecute = nameof(CanForget))]
    private async Task ForgetAsync()
    {
        if (Selected is not { RtlTcp: true, Serial: { } serial }) return;
        try
        {
            await _client.ForgetUsbReceiverAsync(serial, RtlTcpAddress.Family);
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Status = $"Could not forget {serial}: {ex.Message}";
        }
    }

    [RelayCommand]
    private void Cancel() => Done?.Invoke(null);
}

/// <summary>An rtl_tcp server's address as the engine keeps it ("host:port", the host in small letters,
/// port 1234 when not typed), so a server typed twice is one entry and auto-connect finds it in the list.</summary>
public static class RtlTcpAddress
{
    public const string Family = "rtl_tcp";
    public const int DefaultPort = 1234;

    /// <summary>"host:port", or null when the text is not an address.</summary>
    public static string? Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        string t = text.Trim();
        foreach (string scheme in new[] { "rtl_tcp://", "rtltcp://", "tcp://" })
            if (t.StartsWith(scheme, StringComparison.OrdinalIgnoreCase)) t = t[scheme.Length..];
        t = t.TrimEnd('/');
        string host;
        int port = DefaultPort;
        if (t.StartsWith('['))
        {
            int close = t.IndexOf(']');
            if (close < 2) return null;
            string rest = t[(close + 1)..];
            if (rest.Length > 0 && (!rest.StartsWith(':') || !int.TryParse(rest[1..], out port))) return null;
            host = "[" + t[1..close] + "]";
        }
        else
        {
            int colon = t.LastIndexOf(':');
            if (colon >= 0 && t.IndexOf(':') == colon)
            {
                host = t[..colon];
                if (!int.TryParse(t[(colon + 1)..], out port)) return null;
            }
            else if (colon >= 0) return null;
            else host = t;
        }
        if (host.Length == 0 || port is < 1 or > 65535 || host.Any(char.IsWhiteSpace)) return null;
        return $"{host.ToLowerInvariant()}:{port}";
    }
}
