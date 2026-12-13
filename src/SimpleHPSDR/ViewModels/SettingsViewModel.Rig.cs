using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleHPSDR.Engine;

namespace SimpleHPSDR.ViewModels;

/// <summary>
/// Configuration > Rig: an analog transceiver controlled over CAT beside a USB receiver (the
/// receiver shows the band, the rig transmits): on a serial port (Kenwood), or through a TCI
/// server such as 590Ctrl, which then keeps the rig's port. The engine runs the link only while a USB receiver
/// is the connected radio, and keys the rig only if "Key the rig" is ticked. Changes apply as they are made, like the rest of
/// the window; the status line is read once a second while the page is showing.
/// </summary>
public sealed partial class SettingsViewModel
{
    public const string RigKindKenwood = "kenwood";
    public const string RigKindTci = "tci";
    public const int RigTciDefaultPort = 40001;

    /// <summary>The kinds of link, in the engine's names, and what the page calls them.</summary>
    public static readonly (string Kind, string Name)[] RigKinds =
    [
        (RigKindKenwood, "Kenwood (serial CAT)"),
        (RigKindTci, "TCI server (590Ctrl, or the rig's own)"),
    ];
    public string[] RigKindNames { get; } = RigKinds.Select(k => k.Name).ToArray();
    public int[] RigBaudRates { get; } = [4800, 9600, 19200, 38400, 57600, 115200];

    [ObservableProperty] private bool _rigEnabled;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RigIsSerial), nameof(RigIsTci))]
    private int _rigKindIndex;
    [ObservableProperty] private string? _rigPort;
    [ObservableProperty] private string _rigHost = "";
    [ObservableProperty] private double _rigTciPort = RigTciDefaultPort;
    [ObservableProperty] private int _rigBaud = 115200;
    [ObservableProperty] private bool _rigRts = true;
    [ObservableProperty] private bool _rigFollowRig = true;
    [ObservableProperty] private bool _rigDriveRig = true;
    [ObservableProperty] private double _rigCwOffsetHz;
    [ObservableProperty] private bool _rigMuteOnTransmit = true;
    /// <summary>MOX, and programs at this app's CAT or TCI server, key the rig over the link. Off as delivered.</summary>
    [ObservableProperty] private bool _rigKeyRig;
    [ObservableProperty] private double _rigKeyTimeoutSec = 180;

    private string RigKind => RigKinds[Math.Clamp(RigKindIndex, 0, RigKinds.Length - 1)].Kind;
    /// <summary>The serial port's rows show: a Kenwood link.</summary>
    public bool RigIsSerial => RigKind != RigKindTci;
    /// <summary>The TCI server's rows show.</summary>
    public bool RigIsTci => RigKind == RigKindTci;

    /// <summary>The ports the engine's computer has, with the chosen one kept in the list while unplugged.</summary>
    public ObservableCollection<string> RigPorts { get; } = [];

    [ObservableProperty] private string _rigStateText = "";
    [ObservableProperty] private string _rigDetailText = "";
    /// <summary>"ok", "warn" or "off": the colour of the dot beside the state.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RigStateOk), nameof(RigStateWarn), nameof(RigStateOff))]
    private string _rigStateKind = "off";
    public bool RigStateOk => RigStateKind == "ok";
    public bool RigStateWarn => RigStateKind == "warn";
    public bool RigStateOff => RigStateKind == "off";
    [ObservableProperty] private bool _rigTransmittingNow;
    [ObservableProperty] private bool _rigLoaded;

    /// <summary>Set by the window: the Rig page is showing, so its status is worth reading.</summary>
    public bool RigPageShown { get; set; }

    private RigLinkSettingsDto? _rigWas, _rigOrig;
    private bool _rigReading;

    private async Task LoadRigAsync()
    {
        try
        {
            var r = await _client.GetRigLinkAsync();
            _rigWas = _rigOrig = r.Settings;
            PopulateRig(r.Settings);
            ShowRigPorts(r.Ports, r.Settings.Port);
            ShowRigStatus(r);
            RigLoaded = true;
        }
        catch (Exception)
        {
            // An engine without the rig link: the page says so and sends nothing.
            RigLoaded = false;
            RigStateKind = "off";
            RigStateText = "This engine has no rig link.";
            RigDetailText = "";
        }
    }

    private void PopulateRig(RigLinkSettingsDto s)
    {
        RigEnabled = s.Enabled;
        RigKindIndex = Math.Max(0, Array.FindIndex(RigKinds, k => string.Equals(k.Kind, s.Kind, StringComparison.OrdinalIgnoreCase)));
        RigBaud = s.Baud;
        RigRts = s.Rts;
        RigFollowRig = s.FollowRig;
        RigDriveRig = s.DriveRig;
        RigCwOffsetHz = s.CwOffsetHz;
        RigMuteOnTransmit = s.MuteOnTransmit;
        RigKeyRig = s.KeyRig;
        RigKeyTimeoutSec = Math.Clamp(s.KeyTimeoutSec, 10, 600);
        if (s.Port.Length > 0 && !RigPorts.Contains(s.Port)) RigPorts.Add(s.Port);
        RigPort = s.Port.Length > 0 ? s.Port : null;
        RigHost = s.Host ?? "";
        RigTciPort = s.TciPort is > 0 and <= 65535 ? s.TciPort : RigTciDefaultPort;
    }

    /// <summary>For Undo changes: the settings as they were when the window opened.</summary>
    private void RestoreRigFields()
    {
        if (_rigOrig is { } s) PopulateRig(s);
    }

    private RigLinkSettingsDto RigFromFields() => new(
        RigEnabled,
        RigKind,
        (RigPort ?? "").Trim(),
        RigBaud,
        RigRts,
        RigFollowRig,
        RigDriveRig,
        (int)Math.Round(RigCwOffsetHz),
        RigMuteOnTransmit,
        (RigHost ?? "").Trim(),
        (int)Math.Clamp(Math.Round(RigTciPort), 1, 65535),
        RigKeyRig,
        (int)Math.Clamp(Math.Round(RigKeyTimeoutSec), 10, 600));

    private async Task ApplyRigAsync()
    {
        if (_rigWas is not { } was) return;   // never loaded: would overwrite the engine's settings
        var now = RigFromFields();
        if (RigLinkChange.Between(was, now) is not { } change) return;
        var reply = await _client.SetRigLinkAsync(change);
        _rigWas = reply.Settings;
        ShowRigStatus(reply);
    }

    private void ShowRigPorts(IEnumerable<string>? ports, string? keep)
    {
        var want = (ports ?? []).ToList();
        if (keep is { Length: > 0 } k && !want.Contains(k)) want.Add(k);
        // Leave the list alone when nothing changed: replacing it would clear the selection.
        if (want.SequenceEqual(RigPorts)) return;
        bool was = _populating;
        _populating = true;
        try
        {
            var chosen = RigPort;
            RigPorts.Clear();
            foreach (var p in want) RigPorts.Add(p);
            RigPort = chosen;
        }
        finally { _populating = was; }
    }

    private void ShowRigStatus(RigLinkStatusDto r)
    {
        RigTransmittingNow = r.Transmitting;
        bool tci = string.Equals(r.Settings.Kind, RigKindTci, StringComparison.OrdinalIgnoreCase);
        (RigStateKind, RigStateText) = r.State switch
        {
            "off" => ("off", "Off. Tick Rig link and pick the rig's port or TCI server."),
            "waiting" => ("off", "Set up. The link starts when a USB receiver is connected."),
            "opening" => ("warn", tci ? $"Connecting to {r.Settings.Host}:{r.Settings.TciPort}…" : $"Opening {r.Settings.Port}…"),
            "connected" => ("ok", !r.Transmitting ? "Connected"
                : r.Keyed ? "Connected · the rig is keyed from here"
                : r.Settings.MuteOnTransmit ? "Connected · the rig is transmitting (receiver muted)"
                : "Connected · the rig is transmitting"),
            "notAnswering" => ("warn", "Not answering"),
            "poweredOff" => ("warn", tci ? "The server's radio is stopped" : "The rig is switched off"),
            "portError" => ("warn", tci ? "Can't use the TCI server" : "Port error"),
            _ => ("warn", r.State),
        };
        var parts = new List<string>();
        if (r.State == "connected")
        {
            if (r.Model is { Length: > 0 } model) parts.Add(model);
            if (r.FrequencyHz > 0) parts.Add($"{r.FrequencyHz / 1e6:0.000000} MHz");
            if (r.Mode is { Length: > 0 } mode) parts.Add(RigModeName(mode));
        }
        // "waiting" says the same as the state line.
        if (r.Message is { Length: > 0 } msg && r.State != "waiting") parts.Add(msg);
        RigDetailText = string.Join(" · ", parts);
    }

    /// <summary>The rig's mode as the rig's own panel names it.</summary>
    private static string RigModeName(string mode) => mode switch
    {
        "Lsb" => "LSB", "Usb" => "USB", "Cw" => "CW", "CwR" => "CW-R", "Fm" => "FM", "Am" => "AM",
        "Fsk" => "FSK", "FskR" => "FSK-R",
        "DataLsb" => "LSB-DATA", "DataUsb" => "USB-DATA", "DataFm" => "FM-DATA", "DataAm" => "AM-DATA",
        _ => mode,
    };

    /// <summary>Read by the window's timer while the Rig page shows: the state line and the port list.</summary>
    public async Task RefreshRigStatusAsync()
    {
        if (!RigLoaded || !RigPageShown || _rigReading || Loading) return;
        _rigReading = true;
        try
        {
            var r = await _client.GetRigLinkAsync();
            ShowRigStatus(r);
            ShowRigPorts(r.Ports, RigPort);
        }
        catch (Exception) { }
        finally { _rigReading = false; }
    }

    [RelayCommand]
    private async Task RefreshRigPortsAsync()
    {
        if (!RigLoaded) return;
        try
        {
            var r = await _client.GetRigLinkAsync();
            ShowRigPorts(r.Ports, RigPort);
            ShowRigStatus(r);
            Status = RigPorts.Count == 0 ? "No serial ports found. Is the rig's USB cable plugged in?" : "Port list read again.";
        }
        catch (Exception ex) { Status = $"Could not read the ports: {ex.Message}"; }
    }
}
