using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace SimpleHPSDR.Engine;

/// <summary>The radio families that keep their address differently.</summary>
public enum RadioAddressKind
{
    /// <summary>ANAN and other Protocol 2 radios: set-IP command 0x03 on port 1024.</summary>
    Protocol2,
    /// <summary>Metis, Hermes, Angelia, Orion on Protocol 1 firmware: EF FE 03 on port 1024.</summary>
    Protocol1,
    /// <summary>Hermes Lite 2: its configuration EEPROM, over port 1025.</summary>
    HermesLite2,
}

/// <summary>One of this computer's IPv4 networks.</summary>
public sealed record LocalNetwork(IPAddress Address, IPAddress Mask, string Name)
{
    public bool Contains(IPAddress ip) => Masked(ip) == Masked(Address);
    public uint Network => Masked(Address);
    public uint Broadcast => Masked(Address) | ~ToUInt(Mask);
    public IPAddress BroadcastAddress => FromUInt(Broadcast);
    private uint Masked(IPAddress ip) => ToUInt(ip) & ToUInt(Mask);

    internal static uint ToUInt(IPAddress ip)
    {
        var b = ip.GetAddressBytes();
        return (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]);
    }

    internal static IPAddress FromUInt(uint v) => new([(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v]);
}

/// <summary>What the window says about a typed address.</summary>
public enum AddressVerdict { Invalid, OffNetwork, Ok }

/// <summary>
/// Writes a radio's own network address (a fixed IPv4 address, or back to
/// DHCP), the way TAPR's HPSDRProgrammer and deskHPSDR do. Every packet names
/// the radio by its MAC and goes out as a broadcast on each of this computer's
/// networks as well as to the radio's current address, so a radio left on
/// another subnet still hears it. It runs apart from the engine, which must
/// not be connected to the radio. The radio reads the new setting when it
/// starts, so it takes effect after a power cycle.
///
/// Protocol 2 (TAPR newopenhpsdr.go, deskHPSDR p2_programmer.c p2_set_ip):
/// 60 bytes, 0-3 sequence 0, 4 = 0x03, 5-10 MAC, 11-14 address; no reply.
/// 0.0.0.0 means DHCP.
///
/// Protocol 1 (Metis "How it works" V1.33, TAPR changeipaddress.cpp): 63
/// bytes EF FE 03, 3-8 MAC, 9-12 address; the radio answers EF FE 02 + MAC
/// from its new address once the EEPROM is written. 0.0.0.0 means DHCP.
/// </summary>
public static class RadioAddressProgrammer
{
    public const int Port = 1024;
    private const int P2Length = 60, P1Length = 63;
    private static readonly TimeSpan P1ReplyWait = TimeSpan.FromSeconds(6);

    /// <summary>This computer's IPv4 networks that are up, loopback and
    /// link-local ones left out.</summary>
    public static IReadOnlyList<LocalNetwork> LocalNetworks()
    {
        var list = new List<LocalNetwork>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;
                foreach (var u in nic.GetIPProperties().UnicastAddresses)
                {
                    if (u.Address.AddressFamily != AddressFamily.InterNetwork || u.IPv4Mask is null) continue;
                    var b = u.Address.GetAddressBytes();
                    if (b[0] == 127 || (b[0] == 169 && b[1] == 254)) continue;
                    list.Add(new LocalNetwork(u.Address, u.IPv4Mask, nic.Name));
                }
            }
        }
        catch (NetworkInformationException) { }
        return list;
    }

    /// <summary>Checks a typed address. <paramref name="reason"/> says what's
    /// wrong, or which network it's on.</summary>
    public static AddressVerdict Check(string text, IReadOnlyList<LocalNetwork> networks, out IPAddress? address, out string reason)
    {
        address = null;
        text = text.Trim();
        if (ParseDotted(text) is not { } ip)
        {
            reason = text.Length == 0 ? "Type the address, four numbers with dots, such as 192.168.1.50." :
                "That isn't an address: four numbers from 0 to 255 with dots, such as 192.168.1.50.";
            return AddressVerdict.Invalid;
        }
        var b = ip.GetAddressBytes();
        if (b[0] == 0 || b[0] == 127 || b[0] >= 224)
        {
            reason = "That address can't belong to a radio.";
            return AddressVerdict.Invalid;
        }
        if (b[0] == 169 && b[1] == 254)
        {
            reason = "169.254 addresses are the ones a device gives itself when there's no DHCP. Choose Use DHCP instead.";
            return AddressVerdict.Invalid;
        }
        foreach (var n in networks)
        {
            if (!n.Contains(ip)) continue;
            uint v = LocalNetwork.ToUInt(ip);
            if (v == n.Network || v == n.Broadcast)
            {
                reason = $"That's the {(v == n.Network ? "network's own" : "broadcast")} address of {n.Name}, not one for a device.";
                return AddressVerdict.Invalid;
            }
            if (ip.Equals(n.Address))
            {
                reason = "That's this computer's own address.";
                return AddressVerdict.Invalid;
            }
            address = ip;
            reason = $"On this computer's network {n.Address}/{MaskBits(n.Mask)} ({n.Name}).";
            return AddressVerdict.Ok;
        }
        address = ip;
        reason = networks.Count == 0
            ? "This computer has no network to check it against."
            : "That address isn't on any of this computer's networks: " +
              string.Join(", ", networks.Select(n => $"{n.Address}/{MaskBits(n.Mask)}")) +
              ". After the change this computer won't be able to reach the radio.";
        return AddressVerdict.OffNetwork;
    }

    /// <summary>Four decimal numbers from 0 to 255 with dots, as an address;
    /// null for anything else. Built from the numbers because IPAddress.Parse
    /// (and Uri) read "010" as octal, 8, and accept short forms like
    /// "192.168.16", while a person typing 010 means 10.</summary>
    public static IPAddress? ParseDotted(string? text)
    {
        var parts = (text ?? "").Trim().Split('.');
        if (parts.Length != 4 || parts.Any(p => p.Length is 0 or > 3 || !p.All(char.IsAsciiDigit) || int.Parse(p) > 255))
            return null;
        return new IPAddress(parts.Select(p => (byte)int.Parse(p)).ToArray());
    }

    private static int MaskBits(IPAddress mask) => System.Numerics.BitOperations.PopCount(LocalNetwork.ToUInt(mask));

    /// <summary>True if something answers a ping at the address.</summary>
    public static async Task<bool> SomethingAnswersAsync(IPAddress address)
    {
        try
        {
            using var ping = new Ping();
            for (int i = 0; i < 2; i++)
                if ((await ping.SendPingAsync(address, 700)).Status == IPStatus.Success) return true;
        }
        catch (Exception ex) when (ex is PingException or SocketException or PlatformNotSupportedException) { }
        return false;
    }

    /// <summary>"00-1C-C0-A2-13-DD", "001cc0a213dd" or with colons, as six bytes.</summary>
    public static byte[] ParseMac(string mac)
    {
        var hex = new string(mac.Where(Uri.IsHexDigit).ToArray());
        if (hex.Length != 12) throw new FormatException($"Not a MAC address: {mac}");
        return Convert.FromHexString(hex);
    }

    public static byte[] Protocol2Packet(byte[] mac, IPAddress address)
    {
        var p = new byte[P2Length];
        p[4] = 0x03;
        mac.CopyTo(p, 5);
        address.GetAddressBytes().CopyTo(p, 11);
        return p;
    }

    public static byte[] Protocol1Packet(byte[] mac, IPAddress address)
    {
        var p = new byte[P1Length];
        p[0] = 0xEF;
        p[1] = 0xFE;
        p[2] = 0x03;
        mac.CopyTo(p, 3);
        address.GetAddressBytes().CopyTo(p, 9);
        return p;
    }

    /// <summary>The Protocol 1 radio's answer: EF FE 02 and its MAC.</summary>
    public static bool IsProtocol1Reply(byte[] b, byte[] mac) =>
        b.Length >= 9 && b[0] == 0xEF && b[1] == 0xFE && b[2] == 0x02 && b.AsSpan(3, 6).SequenceEqual(mac);

    /// <summary>Where each packet goes: the radio's current address, every
    /// local network's broadcast address, and 255.255.255.255.</summary>
    public static IReadOnlyList<IPEndPoint> Targets(IPAddress? current, IReadOnlyList<LocalNetwork> networks, int port = Port)
    {
        var list = new List<IPAddress>();
        if (current is not null && !current.Equals(IPAddress.Any)) list.Add(current);
        list.AddRange(networks.Select(n => n.BroadcastAddress));
        list.Add(IPAddress.Broadcast);
        return list.Distinct().Select(a => new IPEndPoint(a, port)).ToArray();
    }

    /// <summary>Send the new setting. <paramref name="address"/> null means
    /// DHCP. For Protocol 1 returns the address the radio answered from, or
    /// null if it didn't answer; Protocol 2 radios don't answer, so null.</summary>
    public static async Task<IPAddress?> WriteAsync(RadioAddressKind kind, string mac, IPAddress? current, IPAddress? address,
        IReadOnlyList<LocalNetwork> networks)
    {
        var macBytes = ParseMac(mac);
        var value = address ?? IPAddress.Any;
        var packet = kind switch
        {
            RadioAddressKind.Protocol2 => Protocol2Packet(macBytes, value),
            RadioAddressKind.Protocol1 => Protocol1Packet(macBytes, value),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), "The Hermes Lite 2 is written by Hl2Eeprom."),
        };
        using var udp = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
        udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
        int sent = 0;
        foreach (var target in Targets(current, networks))
        {
            // A network that went away, or one with no route: try the rest.
            try { await udp.SendAsync(packet, target); sent++; }
            catch (SocketException) { }
        }
        if (sent == 0) throw new SocketException((int)SocketError.NetworkUnreachable);
        if (kind != RadioAddressKind.Protocol1) return null;

        using var cts = new CancellationTokenSource(P1ReplyWait);
        try
        {
            while (true)
            {
                UdpReceiveResult r;
                try { r = await udp.ReceiveAsync(cts.Token); }
                catch (SocketException) { await Task.Delay(50, cts.Token); continue; }
                if (IsProtocol1Reply(r.Buffer, macBytes)) return r.RemoteEndPoint.Address;
            }
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }
}

/// <summary>
/// The Hermes Lite 2 keeps its address in its configuration EEPROM (the
/// MCP4662 on I2C bus 2): register 0x06 flags (bit 7 fixed address valid,
/// bit 6 MAC bytes valid, bit 5 prefer DHCP), 0x08-0x0B the address. With
/// no program connected, it takes I2C commands as a 60-byte packet to UDP
/// port 1025, unicast: EF FE 05 7F, C0 = 0x3D&lt;&lt;1, then C1-C4 (write
/// 06 AC reg&lt;&lt;4 value, read 07 AC reg&lt;&lt;4|0C 00). It answers each
/// with a discovery-style reply from port 1025 whose bytes 0x17 and 0x19
/// carry the byte read. A reset command (address 0x3A, value 1) reloads the
/// FPGA, which reads the EEPROM again, so no power cycle is needed. From
/// deskHPSDR p2_programmer.c (hl2_command, hl2_eeprom, hl2_ip_clicked,
/// hl2_dhcp_clicked, hl2_reboot_clicked), the HL2 wiki's Protocol page and
/// its gateware (udp_recv.v, dsopenhpsdr1.v, control.v). Gateware before
/// version 60 uses another I2C address and inverted values (Quisk), so it
/// isn't offered.
/// </summary>
public static class Hl2Eeprom
{
    public const int Port = 1025;
    public const int MinimumGateware = 60;
    private const byte RegFlags = 0x06, RegAddress = 0x08;
    private const byte FlagFixed = 0x80, FlagPreferDhcp = 0x20;
    private static readonly TimeSpan ReplyWait = TimeSpan.FromSeconds(1);
    private const int Attempts = 3;

    public static byte[] CommandPacket(byte address, byte c1, byte c2, byte c3, byte c4)
    {
        var p = new byte[60];
        p[0] = 0xEF; p[1] = 0xFE; p[2] = 0x05; p[3] = 0x7F;
        p[4] = (byte)(address << 1);
        p[5] = c1; p[6] = c2; p[7] = c3; p[8] = c4;
        return p;
    }

    public static byte[] WritePacket(byte register, byte value) => CommandPacket(0x3D, 0x06, 0xAC, (byte)(register << 4), value);
    public static byte[] ReadPacket(byte register) => CommandPacket(0x3D, 0x07, 0xAC, (byte)((register << 4) | 0x0C), 0);
    public static byte[] ResetPacket() => CommandPacket(0x3A, 0, 0, 0, 1);

    /// <summary>The flags to write: fixed address used before DHCP, or DHCP
    /// only. Other bits (the MAC one) stay as they were.</summary>
    public static byte FlagsFor(byte flags, bool fixedAddress) =>
        fixedAddress ? (byte)((flags | FlagFixed) & ~FlagPreferDhcp) : (byte)((flags & ~FlagFixed) | FlagPreferDhcp);

    public static bool IsReply(byte[] b, byte[] mac) =>
        b.Length >= 0x1A && b[0] == 0xEF && b[1] == 0xFE && b.AsSpan(3, 6).SequenceEqual(mac);

    /// <summary>The byte a read returned; null when its two copies disagree.</summary>
    public static byte? ReadValue(byte[] reply) => reply[0x17] == reply[0x19] ? reply[0x19] : null;

    /// <summary>Write the address (null = DHCP), checking every byte, then
    /// restart the radio. The fixed-address flag is cleared before the
    /// address bytes change and set after them.</summary>
    public static async Task WriteAsync(IPAddress radio, string mac, IPAddress? address, IProgress<string> progress)
    {
        var macBytes = RadioAddressProgrammer.ParseMac(mac);
        var target = new IPEndPoint(radio, Port);
        using var udp = new UdpClient(AddressFamily.InterNetwork);
        udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));

        progress.Report("Reading the radio's settings…");
        byte flags = await ReadAsync(udp, target, macBytes, RegFlags);
        if (address is not null)
        {
            // A radio that already has a fixed address goes to DHCP first and
            // to the new address last: if the write stops partway, it comes up
            // on DHCP at its next start, not at a mix of old and new bytes.
            if ((flags & FlagFixed) != 0)
            {
                progress.Report("Writing the setting…");
                await WriteCheckedAsync(udp, target, macBytes, RegFlags, FlagsFor(flags, false));
            }
            var bytes = address.GetAddressBytes();
            for (int i = 0; i < 4; i++)
            {
                progress.Report($"Writing the address, byte {i + 1} of 4…");
                await WriteCheckedAsync(udp, target, macBytes, (byte)(RegAddress + i), bytes[i]);
            }
        }
        progress.Report("Writing the setting…");
        await WriteCheckedAsync(udp, target, macBytes, RegFlags, FlagsFor(flags, address is not null));
        progress.Report("Restarting the radio…");
        await udp.SendAsync(ResetPacket(), target);
    }

    private static async Task WriteCheckedAsync(UdpClient udp, IPEndPoint target, byte[] mac, byte register, byte value)
    {
        await CommandAsync(udp, target, mac, WritePacket(register, value));
        await Task.Delay(15);   // the EEPROM's write cycle
        byte back = await ReadAsync(udp, target, mac, register);
        if (back != value)
            throw new IOException($"The radio's memory reads back {back} at register {register:X2}, not {value}.");
    }

    private static async Task<byte> ReadAsync(UdpClient udp, IPEndPoint target, byte[] mac, byte register) =>
        ReadValue(await CommandAsync(udp, target, mac, ReadPacket(register)))
        ?? throw new IOException($"The radio's answer for register {register:X2} didn't agree with itself.");

    // One request at a time, as the HL2 wants. A reply still queued from an
    // earlier attempt is dropped first so it can't be taken for this one.
    private static async Task<byte[]> CommandAsync(UdpClient udp, IPEndPoint target, byte[] mac, byte[] packet)
    {
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            while (udp.Available > 0)
            {
                var stale = new IPEndPoint(IPAddress.Any, 0);
                try { udp.Receive(ref stale); }
                catch (SocketException) { }
            }
            await udp.SendAsync(packet, target);
            using var cts = new CancellationTokenSource(ReplyWait);
            try
            {
                while (true)
                {
                    UdpReceiveResult r;
                    try { r = await udp.ReceiveAsync(cts.Token); }
                    catch (SocketException) { await Task.Delay(50, cts.Token); continue; }
                    if (r.RemoteEndPoint.Equals(target) && IsReply(r.Buffer, mac)) return r.Buffer;
                }
            }
            catch (OperationCanceledException) { }
        }
        throw new TimeoutException("The radio didn't answer.");
    }
}
