using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleHPSDR.Contracts;
using SimpleHPSDR.Engine;

namespace SimpleHPSDR.ViewModels;

/// <summary>
/// The radio's own network address window, opened from the radio picker (so
/// the engine isn't connected). Use DHCP, or a fixed address that is checked
/// first: a real device address, on one of this computer's networks (another
/// network only with the box ticked), nothing else answering at it. Write
/// asks once more, then sends. The radio takes the new setting when it
/// restarts (an HL2 is restarted for you), and the window then watches
/// discovery for the radio's MAC to say where it came back.
/// </summary>
public sealed partial class RadioAddressViewModel : ObservableObject
{
    private readonly RadioEntry _radio;
    private readonly Func<Task<RadioInfo[]>> _discover;
    private readonly RadioAddressKind _kind;
    private readonly IReadOnlyList<LocalNetwork> _networks = RadioAddressProgrammer.LocalNetworks();
    private readonly CancellationTokenSource _watch = new();
    private IPAddress? _checked;
    // Where the search just before the confirm found the radio: the write and
    // the watch go there, since a DHCP radio may have moved since the window opened.
    private string? _foundAt;

    public RadioAddressViewModel(RadioEntry radio, Func<Task<RadioInfo[]>> discover)
    {
        _radio = radio;
        _discover = discover;
        _kind = KindOf(radio);
        RadioText = $"{radio.Name}, {(radio.Protocol2 ? "Protocol 2" : "Protocol 1")}, firmware {radio.Info.FirmwareVersion}";
        MacText = radio.Mac;
        CurrentText = $"Address now: {radio.Info.IpAddress}";
        SettingText = _kind == RadioAddressKind.HermesLite2 ? Hl2Setting(radio) :
            "The radio doesn't report whether this address is fixed or comes from DHCP.";
        if (Detail("fixedIpAddress") is { } fixedIp) _fixedText = fixedIp;
        _useDhcp = _kind != RadioAddressKind.HermesLite2 || Detail("fixedIpEnabled") is null;
        UntestedText = _kind switch
        {
            RadioAddressKind.Protocol1 => "Not yet tried on a Protocol 1 radio. Please report how it goes.",
            RadioAddressKind.HermesLite2 => "Not yet tried on a Hermes Lite 2. Please report how it goes.",
            _ => "",
        };
        if (_kind == RadioAddressKind.HermesLite2 && Hl2Gateware(radio) is int g && g < Hl2Eeprom.MinimumGateware)
            Blocked = $"This HL2's gateware ({radio.Info.FirmwareVersion}) is older than {Hl2Eeprom.MinimumGateware}. " +
                      "Update it first, or set the address with Quisk.";
        Status = Blocked.Length > 0 ? Blocked : "Choose DHCP or a fixed address, then press Write.";
        Recheck();
    }

    public string RadioText { get; }
    public string MacText { get; }
    public string CurrentText { get; }
    public string SettingText { get; }
    public string UntestedText { get; }
    public bool HasUntested => UntestedText.Length > 0;
    public string Blocked { get; } = "";
    public string RestartText => _kind == RadioAddressKind.HermesLite2
        ? "The radio restarts by itself after the write and comes back with the new setting."
        : "The radio uses the new setting after you turn it off and on.";

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(UseFixed))] private bool _useDhcp;
    [ObservableProperty] private string _fixedText = "";
    [ObservableProperty] private string _checkText = "";
    [ObservableProperty] private bool _checkBad;
    [ObservableProperty] private bool _offNetwork;
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(WriteCommand))] private bool _offNetworkAccepted;
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(WriteCommand))] private bool _valid;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Idle))]
    [NotifyCanExecuteChangedFor(nameof(WriteCommand), nameof(ConfirmCommand), nameof(BackCommand))] private bool _busy;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Editing))]
    [NotifyCanExecuteChangedFor(nameof(WriteCommand), nameof(ConfirmCommand), nameof(BackCommand))] private bool _confirming;
    [ObservableProperty] private string _confirmText = "";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Editing))] [NotifyCanExecuteChangedFor(nameof(WriteCommand))]
    private bool _finished;
    [ObservableProperty] private string _result = "";
    [ObservableProperty] private string _prompt = "";

    public bool UseFixed
    {
        get => !UseDhcp;
        set => UseDhcp = !value;
    }
    public bool Idle => !Busy;
    public bool Editing => !Confirming && !Finished && Blocked.Length == 0;
    public bool HasResult => Result.Length > 0;
    public bool HasPrompt => Prompt.Length > 0;
    partial void OnResultChanged(string value) => OnPropertyChanged(nameof(HasResult));
    partial void OnPromptChanged(string value) => OnPropertyChanged(nameof(HasPrompt));
    partial void OnUseDhcpChanged(bool value) => Recheck();
    partial void OnFixedTextChanged(string value) => Recheck();

    private void Recheck()
    {
        OffNetworkAccepted = false;
        // Invalid until checked, so a stale Valid can't let a fixed entry
        // through as null, which would read as DHCP.
        Valid = false;
        if (UseDhcp)
        {
            _checked = null;
            CheckText = "";
            CheckBad = OffNetwork = false;
            Valid = true;
            return;
        }
        var verdict = RadioAddressProgrammer.Check(FixedText, _networks, out _checked, out var reason);
        CheckText = reason;
        CheckBad = verdict != AddressVerdict.Ok;
        OffNetwork = verdict == AddressVerdict.OffNetwork;
        Valid = verdict != AddressVerdict.Invalid;
    }

    private bool CanWrite() => Valid && (!OffNetwork || OffNetworkAccepted) && !Busy && !Confirming && !Finished && Blocked.Length == 0;

    /// <summary>Checks the radio and the address, then asks to confirm.</summary>
    [RelayCommand(CanExecute = nameof(CanWrite))]
    private async Task WriteAsync()
    {
        Busy = true;
        try
        {
            // A fixed address must have passed the check; null means DHCP.
            if (!UseDhcp && _checked is null)
            {
                Status = "Check the address first.";
                return;
            }
            Status = "Checking the radio…";
            var now = (await _discover()).FirstOrDefault(r => SameMac(r.MacAddress, _radio.Mac));
            if (now is null)
            {
                Status = "The radio didn't answer a search just now. Check it's on, then try again.";
                return;
            }
            if (now.Busy)
            {
                Status = "The radio is in use by a program. Close that program first.";
                return;
            }
            if (_checked is { } ip && !ip.Equals(IPAddress.Parse(now.IpAddress)))
            {
                Status = $"Checking that nothing else uses {ip}…";
                if (await RadioAddressProgrammer.SomethingAnswersAsync(ip))
                {
                    Status = $"Something on the network already answers at {ip}. Choose another address.";
                    return;
                }
            }
            _foundAt = now.IpAddress;
            ConfirmText = (_checked is { } a ? $"Give the radio the fixed address {a}?" : "Put the radio back on DHCP?") +
                          $"  Radio {_radio.Mac}, now at {now.IpAddress}.";
            Confirming = true;
            Status = "";
        }
        catch (Exception ex)
        {
            Status = $"Couldn't check the radio: {ex.Message}";
        }
        finally
        {
            Busy = false;
        }
    }

    private bool CanAnswer() => Confirming && !Busy;

    [RelayCommand(CanExecute = nameof(CanAnswer))]
    private void Back()
    {
        Confirming = false;
        Status = "Nothing was written.";
    }

    [RelayCommand(CanExecute = nameof(CanAnswer))]
    private async Task ConfirmAsync()
    {
        if (!UseDhcp && _checked is null)
        {
            Confirming = false;
            Status = "Nothing was written: check the address first.";
            return;
        }
        Busy = true;
        var before = _foundAt ?? _radio.Info.IpAddress;
        try
        {
            var current = IPAddress.Parse(before);
            if (_kind == RadioAddressKind.HermesLite2)
            {
                await Hl2Eeprom.WriteAsync(current, _radio.Mac, _checked, new Progress<string>(s => Status = s));
                Result = "Written and checked.";
                Prompt = "";
                Status = "Waiting for the radio to restart…";
            }
            else
            {
                Status = "Sending…";
                var answer = await RadioAddressProgrammer.WriteAsync(_kind, _radio.Mac, current, _checked, _networks);
                if (_kind == RadioAddressKind.Protocol1)
                    Result = answer is null ? "" : $"The radio confirmed the change (it answered from {answer}).";
                if (_kind == RadioAddressKind.Protocol1 && answer is null)
                    Status = "The radio didn't confirm, which older firmware may not do.";
                Prompt = "Now turn the radio off, wait a few seconds, and turn it back on. " +
                         "Until you do, it can't be connected.";
                if (Status == "Sending…") Status = "Waiting for the radio to restart…";
            }
            Confirming = false;
            Finished = true;
            _ = WatchAsync(before);
        }
        catch (Exception ex)
        {
            Confirming = false;
            Status = _kind == RadioAddressKind.HermesLite2
                ? $"{ex.Message} The setting may be half written: the radio keeps working for now, but it may be set to DHCP from its next restart, so check it and write again."
                : $"Couldn't send: {ex.Message}";
        }
        finally
        {
            Busy = false;
        }
    }

    // Until the radio is back or the window closes: wait for it to go
    // missing from a search (off, or restarting), then to show up again.
    private async Task WatchAsync(string before)
    {
        bool gone = false;
        // An HL2 restarts itself in a few seconds and may never be caught
        // missing between two searches; after this it counts as restarted.
        var restartedBy = DateTime.UtcNow + TimeSpan.FromSeconds(20);
        try
        {
            while (true)
            {
                await Task.Delay(2000, _watch.Token);
                RadioInfo? seen = null;
                try { seen = (await _discover()).FirstOrDefault(r => SameMac(r.MacAddress, _radio.Mac)); }
                catch (Exception) { }
                if (seen is null)
                {
                    if (!gone && _checked is not null && OffNetwork)
                        Status = "Waiting for the radio. On another network, this computer may not find it.";
                    gone = true;
                    continue;
                }
                bool moved = seen.IpAddress != before;
                if (_kind != RadioAddressKind.HermesLite2 && !gone)
                {
                    // A Protocol 1 or 2 radio may answer searches from its new
                    // address at once, but it can't be connected until it has
                    // been turned off and on, so that's what counts.
                    if (moved)
                        Status = $"The radio already answers at {seen.IpAddress}, but it can't be connected " +
                                 "until you power-cycle it.";
                    continue;
                }
                if (!gone && !moved && DateTime.UtcNow <= restartedBy) continue;
                Report(seen.IpAddress, before);
                return;
            }
        }
        catch (OperationCanceledException) { }
    }

    private void Report(string now, string before)
    {
        Prompt = "";
        if (_checked is { } wanted)
        {
            if (now == wanted.ToString())
            {
                Result = $"Done: the radio is now at {now}.";
                Status = "You can close this window and connect.";
            }
            else
            {
                Result = "";
                Prompt = now == before
                    ? $"The radio came back at {now}, its old address: the change didn't take. " +
                      "An ANAN-G2 or G2-1K can't be changed here: its address is set on the G2's own Pi."
                    : $"The radio came back at {now}, not {wanted}.";
                Status = "";
            }
        }
        else
        {
            Result = $"Done: the radio came back at {now}" + (now == before ? ", the same address as before." : ".");
            Status = "On DHCP the router chooses the address. You can close this window and connect.";
        }
    }

    /// <summary>The window closed.</summary>
    public void StopWatching() => _watch.Cancel();

    public static RadioAddressKind KindOf(RadioEntry radio) =>
        radio.Protocol2 ? RadioAddressKind.Protocol2 :
        radio.Info.BoardId == nameof(HpsdrBoardKind.HermesLite2) ? RadioAddressKind.HermesLite2 :
        RadioAddressKind.Protocol1;

    private string? Detail(string key) => _radio.Info.Details?.GetValueOrDefault(key);

    private static string Hl2Setting(RadioEntry radio)
    {
        var d = radio.Info.Details;
        if (d?.GetValueOrDefault("fixedIpEnabled") is null) return "Set to DHCP.";
        var ip = d.GetValueOrDefault("fixedIpAddress") ?? "?";
        return d.GetValueOrDefault("fixedIpOverridesDhcp") is null
            ? $"Set to the fixed address {ip}."
            : $"Set to DHCP first, then the fixed address {ip} if DHCP doesn't answer.";
    }

    private static int? Hl2Gateware(RadioEntry radio) =>
        int.TryParse(radio.Info.FirmwareVersion.Split('.')[0], out int v) ? v : null;

    private static bool SameMac(string a, string b) =>
        string.Equals(new string(a.Where(Uri.IsHexDigit).ToArray()), new string(b.Where(Uri.IsHexDigit).ToArray()),
            StringComparison.OrdinalIgnoreCase);
}
