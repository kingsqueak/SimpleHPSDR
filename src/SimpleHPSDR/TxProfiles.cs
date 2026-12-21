using System.Text.Json;
using System.Text.Json.Serialization;
using SimpleHPSDR.Dsp;
using SimpleHPSDR.Engine;
using SimpleHPSDR.Contracts;

namespace SimpleHPSDR;

/// <summary>The TX Audio page of Config, saved under a name. Nothing else: older
/// profiles' PureSignal settings are ignored on load and dropped on the next save.</summary>
public sealed record TxAudioProfile(
    string Name,
    int LowCutHz,
    int HighCutHz,
    TxLevelingConfig Leveling,
    double LevelerMaxGainDb,
    LegacyTxEqConfig Equalizer,
    CfcConfig Cfc,
    DexpConfig NoiseGate,
    TxPhaseRotatorConfig PhaseRotator,
    int? ReleaseDelayMs = null,   // null in profiles saved before it existed: leave as is
    ParametricEqSettings? ParametricEq = null, // null: the graphic EQ
    bool? TxFilterFollowsRx = null,            // null in older profiles: leave as is
    SimpleExpanderConfig? SimpleExpander = null, // null in older profiles: leave as is
    SimpleStudioConfig? SimpleStudio = null)     // null in older profiles: leave the chain as is
{
    public const string DefaultName = "Default";

    /// <summary>PTT release delay to start with. The engine already holds
    /// transmit for the speech still in the TX chain, so this is only a short
    /// extra wait (user-tested on air; 275 before 0.10.7).</summary>
    public const int DefaultReleaseDelayMs = TimingDefaults.ReleaseDelayMs;

    /// <summary>The starting point, from DefaultTxProfile.json: the operator's tested setup.</summary>
    public static TxAudioProfile Default => TxProfileStore.BuiltInDefault;
}

/// <summary>
/// TX audio profiles as JSON files in the app data folder (tx-profiles/).
/// The station engine has no profile store of its own, so these belong to
/// SimpleHPSDR; "Default" is built in and can't be overwritten.
/// </summary>
public static class TxProfileStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>The built-in profile.</summary>
    public static TxAudioProfile BuiltInDefault { get; } = ReadBuiltIn();

    private static TxAudioProfile ReadBuiltIn()
    {
        using var stream = typeof(TxProfileStore).Assembly.GetManifestResourceStream("DefaultTxProfile.json")!;
        return JsonSerializer.Deserialize<TxAudioProfile>(stream, Json)!;
    }

    private static string Dir
    {
        get
        {
            var dir = Path.Combine(EngineHost.DataDir, "tx-profiles");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    private static string FileFor(string name)
    {
        var safe = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
        return Path.Combine(Dir, safe + ".json");
    }

    /// <summary>Default first, then saved profiles by name.</summary>
    public static List<string> Names()
    {
        var saved = Directory.EnumerateFiles(Dir, "*.json")
            .Select(Load)
            .OfType<TxAudioProfile>()
            .Select(p => p.Name)
            .Where(n => !IsDefault(n))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase);
        return [TxAudioProfile.DefaultName, .. saved];
    }

    public static bool IsDefault(string name) =>
        string.Equals(name, TxAudioProfile.DefaultName, StringComparison.OrdinalIgnoreCase);

    public static TxAudioProfile? Get(string name) =>
        IsDefault(name) ? TxAudioProfile.Default : Load(FileFor(name));

    /// <summary>True when a different saved profile already owns the file this name
    /// maps to ("a/b" and "a:b" both become "a_b.json").</summary>
    public static bool NameClashes(string name) =>
        Get(name) is { } other && !string.Equals(other.Name, name, StringComparison.Ordinal);

    public static void Save(TxAudioProfile profile)
    {
        if (IsDefault(profile.Name)) throw new InvalidOperationException("The Default profile can't be overwritten.");
        File.WriteAllText(FileFor(profile.Name), JsonSerializer.Serialize(profile, Json));
    }

    public static void Delete(string name)
    {
        if (!IsDefault(name)) File.Delete(FileFor(name));
    }

    /// <summary>Send a profile's full records to the engine and keep the app-side
    /// parts (TX cuts for the main window, follow-RX, parametric EQ) in
    /// <paramref name="app"/>. Shared by Config and the main window's selector.
    /// The caller records <see cref="Settings.LastTxProfile"/> once it has worked.</summary>
    public static async Task ApplyAsync(StationClient client, Settings? app, TxAudioProfile p)
    {
        if (app is not null)
        {
            // The main window carries these into modes the engine keeps apart.
            (app.TxLowCutHz, app.TxHighCutHz) = (p.LowCutHz, p.HighCutHz);
            if (p.TxFilterFollowsRx is { } follows) app.TxFilterFollowsRx = follows;
            app.Save();
        }
        await TxCuts.SendAsync(client, p.LowCutHz, p.HighCutHz);
        await client.SetTxLevelingAsync(p.Leveling);
        await client.SetLevelerMaxGainAsync(p.LevelerMaxGainDb);
        await client.SetTxEqAsync(p.Equalizer);
        await client.SetCfcAsync(p.Cfc);
        await client.SetDexpAsync(p.NoiseGate);
        if (p.SimpleExpander is { } expander)
            await client.SetSimpleExpanderAsync(expander);
        await client.SetPhaseRotatorAsync(p.PhaseRotator);
        // Older profiles have no chain: it stays as it is. Loading never opens its
        // window. An engine without SimpleStudio reports none and gets none.
        if (p.SimpleStudio is { } studio && (await client.GetStateAsync()).SimpleStudio is not null)
            await client.SetSimpleStudioAsync(studio);
        if (p.ReleaseDelayMs is int tail)
            await client.SetTxTailDelayAsync(tail);
        if (app is not null)
            app.ParametricEq = p.ParametricEq ?? app.ParametricEq with { Enabled = false };
    }

    /// <summary>File extension for a profile shared between stations (plain JSON inside).</summary>
    public const string ShareExtension = "shtx";

    /// <summary>Write a profile to share with another station. Only TX audio
    /// settings are in it: nothing about the radio, its power or calibration.</summary>
    public static async Task ExportAsync(string name, Stream stream)
    {
        var profile = Get(name) ?? throw new InvalidOperationException($"Profile \"{name}\" could not be read.");
        await JsonSerializer.SerializeAsync(stream, profile, Json);
    }

    /// <summary>Add a profile from another station under a name that's free
    /// ("Default" and names in use get " (2)", " (3)"…). Returns the name.</summary>
    public static async Task<string> ImportAsync(Stream stream)
    {
        TxAudioProfile? p;
        try { p = await JsonSerializer.DeserializeAsync<TxAudioProfile>(stream, Json); }
        catch (JsonException) { p = null; }
        if (p is null || string.IsNullOrWhiteSpace(p.Name) || p.Leveling is null || p.Equalizer is null
            || p.Cfc is null || p.NoiseGate is null || p.PhaseRotator is null)
            throw new InvalidDataException("That file isn't a SimpleHPSDR TX profile, or it's damaged.");
        string baseName = p.Name.Trim(), name = baseName;
        for (int n = 2; IsDefault(name) || File.Exists(FileFor(name)); n++) name = $"{baseName} ({n})";
        Save(p with { Name = name });
        return name;
    }

    /// <summary>Saved profiles still on the old PTT release default get the new
    /// one (once, with the other timing defaults). Returns how many changed.</summary>
    public static int MoveOldReleaseDelay()
    {
        int moved = 0;
        if (!Directory.Exists(Dir)) return 0;
        foreach (var path in Directory.GetFiles(Dir, "*.json"))
        {
            if (Load(path) is not { ReleaseDelayMs: TimingDefaults.OldReleaseDelayMs } p) continue;
            try
            {
                File.WriteAllText(path, JsonSerializer.Serialize(
                    p with { ReleaseDelayMs = TimingDefaults.ReleaseDelayMs }, Json));
                moved++;
            }
            // A read-only or locked profile keeps its value; the rest still move.
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return moved;
    }

    private static TxAudioProfile? Load(string path)
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<TxAudioProfile>(File.ReadAllText(path), Json) : null; }
        catch (Exception ex) when (ex is JsonException or IOException) { return null; }
    }
}
