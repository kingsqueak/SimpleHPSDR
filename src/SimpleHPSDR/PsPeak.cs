namespace SimpleHPSDR;

/// <summary>
/// PureSignal's HW peak: the level the transmit feedback reaches when the
/// transmitter is at full scale. It belongs to the radio (0.2899 on a
/// 7000DLE), not to the signal. WDSP's calcc uses it to work out how loud each
/// sample was, and iqc then applies the correction by the true level, so a HW
/// peak that is 3% off puts the whole correction 3% off in level: 2-TONE's
/// IMD3 was -45 dBc at 0.2984 and -54 at 0.288 (7000DLE and RF2K-S,
/// 2026-12-28), however close the signal came to HW peak.
/// calcc also needs samples in its top level step (93.75-100% of HW peak) to
/// calibrate at all. 2-TONE, at 98% of full scale, reaches it.
/// </summary>
public static class PsPeak
{
    // Two tones together lower than this don't reach calcc's top step well
    // enough to measure from.
    private const double MinTestLevel = 0.95;
    private const double TestTolerance = 0.012;

    /// <summary>Below this share of HW peak calibration may never finish.</summary>
    public const double LowShare = 0.94;
    /// <summary>Above this share the signal is really over HW peak: the
    /// limiter holds voice at full scale, give or take a percent.</summary>
    public const double HighShare = 1.02;

    /// <summary>The share of full scale a transmission peaks at: known for
    /// 2-TONE from its level, and taken as full scale for voice.</summary>
    public static double Level(bool testSignal, double toneMag) =>
        testSignal && 2 * toneMag is >= MinTestLevel and <= 1 ? 2 * toneMag : 1;

    /// <summary>The HW peak a measured signal peak works out to.</summary>
    public static double FromSignal(double measuredPeak, double level) => Math.Round(measuredPeak / level, 4);

    /// <summary>HW peak agrees with the signal.</summary>
    public static bool Suits(double measuredPeak, double hwPeak, double level) =>
        measuredPeak > 0 && hwPeak > 0
        && (level < 1 ? Math.Abs(measuredPeak / level / hwPeak - 1) <= TestTolerance
                      : measuredPeak / hwPeak is >= LowShare and <= HighShare);

    /// <summary>The HW peak to switch to, or null to keep the current one.
    /// 2-TONE measures it. Voice may not be at full scale, so it changes
    /// HW peak only when it's plainly over it or calibration is stuck.</summary>
    public static double? Change(double current, double measuredPeak, double level, bool stuck)
    {
        if (measuredPeak <= 0 || current <= 0 || Suits(measuredPeak, current, level)) return null;
        return level < 1 || stuck || measuredPeak / current > HighShare ? FromSignal(measuredPeak, level) : null;
    }
}
