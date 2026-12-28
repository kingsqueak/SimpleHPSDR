namespace SimpleHPSDR.Engine;

/// <summary>One PureSignal test (2-TONE with PS armed, from a reset): collects
/// the IMD3 readings and says in words whether PureSignal is correcting and
/// what it does. Radios start correcting within half a second (issue 14), so the
/// engine holds the correction off for the first HoldMs, and a reading only
/// counts as "without PureSignal" when the engine said no correction was on.</summary>
public sealed class PsImdTest
{
    /// <summary>Correction held off this long after key-down.</summary>
    public const int HoldMs = 2500;
    // On the 7000DLE with an amplifier it settled about 13 s after it started:
    // IMD3 -38 to -55 dBc (2026-11-09). Settled = the last 3 s within 1.5 dB.
    private const double StartFrom = 0.6, StartTo = 3;
    private const double SettleMinSeconds = 10, SettleSpanDb = 1.5;
    private const int SettleReadings = 6;     // 3 s at two a second
    // Smaller drops than this are the meter and the amplifier warming up.
    private const int RealDropDb = 3;

    private readonly List<(double T, double Imd3, bool Correcting)> _run = [];
    private bool _settled;   // once settled, it stays settled for the run

    public void Clear()
    {
        _run.Clear();
        _settled = false;
    }

    /// <param name="t">Seconds since the reset.</param>
    /// <param name="imd3">How far IMD3 is below the tones, positive dB.</param>
    /// <param name="correcting">PureSignal's correction was on for this reading.</param>
    public string Add(double t, double imd3, bool correcting)
    {
        _run.Add((t, imd3, correcting));

        var start = _run.Where(x => x.T >= StartFrom && x.T <= StartTo).ToList();
        var clean = start.Where(x => !x.Correcting).ToList();
        bool haveWithout = clean.Count > 0;

        var last = _run.TakeLast(SettleReadings).Select(x => x.Imd3).ToList();
        _settled |= t >= SettleMinSeconds && last.Count == SettleReadings && last.Max() - last.Min() <= SettleSpanDb;
        if (!_settled)
            return correcting
                ? "PureSignal is correcting and still settling: keep 2-TONE on (about 20 s)."
                : t <= StartTo + 1
                    ? "Measuring your signal without PureSignal first: keep 2-TONE on (about 20 s)."
                    : "PureSignal isn't correcting yet: keep 2-TONE on (about 20 s).";

        // Whole dB throughout, so the difference matches the numbers shown.
        int now = Round(Median(last));
        if (!correcting)
            return $"PureSignal is not correcting: IMD3 −{now} dBc is your signal without it.";
        if (start.Count == 0)
            return $"PureSignal is correcting: IMD3 is −{now} dBc with it.";

        int before = Round(Median((haveWithout ? clean : start).Select(x => x.Imd3)));
        int gain = now - before;
        if (gain <= -RealDropDb)
            return $"PureSignal is correcting, but IMD3 went from −{before} to −{now} dBc during the test. " +
                   "Check the feedback level (128-181) and HW peak.";
        if (haveWithout)
            return gain > 0
                ? $"PureSignal is correcting: IMD3 −{before} dBc without it, −{now} dBc with it. {gain} dB cleaner."
                : $"PureSignal is correcting: IMD3 is −{now} dBc with it, about the same as without it.";
        return gain >= RealDropDb
            ? $"PureSignal is correcting: IMD3 is −{now} dBc with it, {gain} dB cleaner than at the start of the test."
            : $"PureSignal is correcting: IMD3 is −{now} dBc with it. It started correcting too quickly to measure your signal without it.";
    }

    private static int Round(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);

    private static double Median(IEnumerable<double> v)
    {
        var a = v.OrderBy(x => x).ToArray();
        return a[a.Length / 2];
    }
}
