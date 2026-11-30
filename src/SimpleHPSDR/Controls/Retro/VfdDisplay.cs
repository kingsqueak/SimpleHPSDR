using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SimpleHPSDR.Controls.Retro;

/// <summary>What the middle meter row shows.</summary>
public enum VfdMidMeter { Swr, Alc, Comp }

/// <summary>
/// The retro view's fluorescent display, drawn in code: the main, transmit
/// and sub frequencies in seven-segment digits, the annunciators, three bar
/// meters of 30 segments each and the analogue sub-scale. It is 720 x 116
/// panel units and scales to whatever box it is given. It only shows what its
/// properties say; it knows nothing of the radio or the view model.
/// </summary>
public sealed class VfdDisplay : Control
{
    public static readonly StyledProperty<bool> PowerOnProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(PowerOn), true);
    public static readonly StyledProperty<bool> DimProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(Dim));
    public static readonly StyledProperty<long> MainHzProperty = AvaloniaProperty.Register<VfdDisplay, long>(nameof(MainHz));
    public static readonly StyledProperty<string?> EntryTextProperty = AvaloniaProperty.Register<VfdDisplay, string?>(nameof(EntryText));
    public static readonly StyledProperty<int> OffsetHzProperty = AvaloniaProperty.Register<VfdDisplay, int>(nameof(OffsetHz));
    public static readonly StyledProperty<long> TxHzProperty = AvaloniaProperty.Register<VfdDisplay, long>(nameof(TxHz));
    public static readonly StyledProperty<long> SubHzProperty = AvaloniaProperty.Register<VfdDisplay, long>(nameof(SubHz));
    public static readonly StyledProperty<bool> SubOnProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(SubOn));
    public static readonly StyledProperty<string?> RxVfoProperty = AvaloniaProperty.Register<VfdDisplay, string?>(nameof(RxVfo), "A");
    public static readonly StyledProperty<bool> SplitProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(Split));
    public static readonly StyledProperty<bool> TfWatchProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(TfWatch));
    public static readonly StyledProperty<bool> FLockProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(FLock));
    public static readonly StyledProperty<bool> DataProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(Data));
    public static readonly StyledProperty<bool> PrgProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(Prg));
    public static readonly StyledProperty<bool> ScanProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(Scan));
    public static readonly StyledProperty<bool> MScrProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(MScr));
    public static readonly StyledProperty<bool> RitProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(Rit));
    public static readonly StyledProperty<bool> XitProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(Xit));
    public static readonly StyledProperty<bool> FineProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(Fine));
    public static readonly StyledProperty<bool> MChProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(MCh));
    public static readonly StyledProperty<string?> Filter1TextProperty = AvaloniaProperty.Register<VfdDisplay, string?>(nameof(Filter1Text));
    public static readonly StyledProperty<string?> Filter2TextProperty = AvaloniaProperty.Register<VfdDisplay, string?>(nameof(Filter2Text));
    public static readonly StyledProperty<double> TopMeterProperty = AvaloniaProperty.Register<VfdDisplay, double>(nameof(TopMeter));
    public static readonly StyledProperty<double> MidMeterProperty = AvaloniaProperty.Register<VfdDisplay, double>(nameof(MidMeter));
    public static readonly StyledProperty<double> SubMeterProperty = AvaloniaProperty.Register<VfdDisplay, double>(nameof(SubMeter));
    public static readonly StyledProperty<bool> TransmittingProperty = AvaloniaProperty.Register<VfdDisplay, bool>(nameof(Transmitting));
    public static readonly StyledProperty<VfdMidMeter> MidMeterKindProperty = AvaloniaProperty.Register<VfdDisplay, VfdMidMeter>(nameof(MidMeterKind));
    public static readonly StyledProperty<double> PowerFullScaleProperty = AvaloniaProperty.Register<VfdDisplay, double>(nameof(PowerFullScale), 150.0);

    /// <summary>Off: the glass is dark, as with the radio switched off.</summary>
    public bool PowerOn { get => GetValue(PowerOnProperty); set => SetValue(PowerOnProperty, value); }
    /// <summary>The DIM key: everything lit at half brightness.</summary>
    public bool Dim { get => GetValue(DimProperty); set => SetValue(DimProperty, value); }
    /// <summary>The big frequency, shown to 10 Hz. It also places the pointer on the analogue scale.</summary>
    public long MainHz { get => GetValue(MainHzProperty); set => SetValue(MainHzProperty, value); }
    /// <summary>While not null, the digits keyed in so far (kHz) take the big frequency's place.</summary>
    public string? EntryText { get => GetValue(EntryTextProperty); set => SetValue(EntryTextProperty, value); }
    /// <summary>The RIT/XIT offset shown beside the big frequency.</summary>
    public int OffsetHz { get => GetValue(OffsetHzProperty); set => SetValue(OffsetHzProperty, value); }
    /// <summary>The transmit frequency, on the upper small row.</summary>
    public long TxHz { get => GetValue(TxHzProperty); set => SetValue(TxHzProperty, value); }
    /// <summary>The sub receiver's frequency, on the lower small row, in amber, while <see cref="SubOn"/>.</summary>
    public long SubHz { get => GetValue(SubHzProperty); set => SetValue(SubHzProperty, value); }
    public bool SubOn { get => GetValue(SubOnProperty); set => SetValue(SubOnProperty, value); }
    /// <summary>Which of the A, B and M marks is lit: "A", "B" or "M".</summary>
    public string? RxVfo { get => GetValue(RxVfoProperty); set => SetValue(RxVfoProperty, value); }
    public bool Split { get => GetValue(SplitProperty); set => SetValue(SplitProperty, value); }
    public bool TfWatch { get => GetValue(TfWatchProperty); set => SetValue(TfWatchProperty, value); }
    public bool FLock { get => GetValue(FLockProperty); set => SetValue(FLockProperty, value); }
    public bool Data { get => GetValue(DataProperty); set => SetValue(DataProperty, value); }
    public bool Prg { get => GetValue(PrgProperty); set => SetValue(PrgProperty, value); }
    public bool Scan { get => GetValue(ScanProperty); set => SetValue(ScanProperty, value); }
    public bool MScr { get => GetValue(MScrProperty); set => SetValue(MScrProperty, value); }
    public bool Rit { get => GetValue(RitProperty); set => SetValue(RitProperty, value); }
    public bool Xit { get => GetValue(XitProperty); set => SetValue(XitProperty, value); }
    /// <summary>The star that marks fine tuning.</summary>
    public bool Fine { get => GetValue(FineProperty); set => SetValue(FineProperty, value); }
    public bool MCh { get => GetValue(MChProperty); set => SetValue(MChProperty, value); }
    /// <summary>The width shown under "8.83", for example "2.7k".</summary>
    public string? Filter1Text { get => GetValue(Filter1TextProperty); set => SetValue(Filter1TextProperty, value); }
    /// <summary>The width shown under "455".</summary>
    public string? Filter2Text { get => GetValue(Filter2TextProperty); set => SetValue(Filter2TextProperty, value); }
    /// <summary>The top bar meter, 0 to 30 segments: signal on receive
    /// (<see cref="SegmentsForDbm"/>), power on transmit (<see cref="SegmentsForWatts"/>).</summary>
    public double TopMeter { get => GetValue(TopMeterProperty); set => SetValue(TopMeterProperty, value); }
    /// <summary>The middle bar meter, 0 to 30 segments; <see cref="MidMeterKind"/> says of what.</summary>
    public double MidMeter { get => GetValue(MidMeterProperty); set => SetValue(MidMeterProperty, value); }
    /// <summary>The sub receiver's signal, 0 to 30 segments.</summary>
    public double SubMeter { get => GetValue(SubMeterProperty); set => SetValue(SubMeterProperty, value); }
    /// <summary>On transmit the top row is the power meter, with its own scale.</summary>
    public bool Transmitting { get => GetValue(TransmittingProperty); set => SetValue(TransmittingProperty, value); }
    public VfdMidMeter MidMeterKind { get => GetValue(MidMeterKindProperty); set => SetValue(MidMeterKindProperty, value); }
    /// <summary>The watts at the right-hand end of the power scale.</summary>
    public double PowerFullScale { get => GetValue(PowerFullScaleProperty); set => SetValue(PowerFullScaleProperty, value); }

    /// <summary>The display's size in panel units.</summary>
    public const double DesignWidth = 720, DesignHeight = 116;
    public const int MeterSegments = 30;

    /// <summary>Signal in dBm to segments: S9 (-73 dBm) is 18, two segments
    /// an S unit below it, four segments for every 20 dB above.</summary>
    public static double SegmentsForDbm(double dbm) =>
        Math.Clamp(dbm <= -73 ? 18 + (dbm + 73) / 3 : 18 + (dbm + 73) / 5, 0, MeterSegments);

    /// <summary>Power to segments, full scale at <paramref name="fullScaleWatts"/>.</summary>
    public static double SegmentsForWatts(double watts, double fullScaleWatts) =>
        fullScaleWatts > 0 ? Math.Clamp(watts / fullScaleWatts * MeterSegments, 0, MeterSegments) : 0;

    /// <summary>SWR to segments on the SWR scale: 1.5 is 5, 2 is 9, 3 is 13 (where the red starts).</summary>
    public static double SegmentsForSwr(double swr)
    {
        if (double.IsNaN(swr) || swr <= 1) return swr > 0 ? 1 : 0;
        if (swr <= 2) return 1 + (swr - 1) * 8;
        if (swr <= 3) return 9 + (swr - 2) * 4;
        return Math.Min(MeterSegments, 13 + 17 * (1 - 3 / swr));
    }

    static VfdDisplay() =>
        AffectsRender<VfdDisplay>(PowerOnProperty, DimProperty, MainHzProperty, EntryTextProperty, OffsetHzProperty,
            TxHzProperty, SubHzProperty, SubOnProperty, RxVfoProperty, SplitProperty, TfWatchProperty, FLockProperty,
            DataProperty, PrgProperty, ScanProperty, MScrProperty, RitProperty, XitProperty, FineProperty, MChProperty,
            Filter1TextProperty, Filter2TextProperty, TopMeterProperty, MidMeterProperty, SubMeterProperty,
            TransmittingProperty, MidMeterKindProperty, PowerFullScaleProperty);

    private static readonly Color Vfd = Color.Parse("#e6f4ff"), Amber = Color.Parse("#ffab36"), Red = Color.Parse("#ff4a3a");
    private static readonly IBrush VfdBrush = new SolidColorBrush(Vfd);
    private static readonly IBrush AmberBrush = new SolidColorBrush(Amber);
    private static readonly IBrush RedBrush = new SolidColorBrush(Red);
    private static readonly IBrush Unlit = new SolidColorBrush(Color.Parse("#1c1e20"));       // an annunciator that is off
    private static readonly IBrush SegmentOff = new SolidColorBrush(Color.Parse("#131517"));  // a digit segment that is off
    private static readonly IBrush BarOff = new SolidColorBrush(Color.Parse("#141618"));
    private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#050505"));         // lettering on a lit box
    private static readonly IBrush Surround = new SolidColorBrush(Color.Parse("#050506"));
    private static readonly IBrush Glass = RetroPaint.Vertical((0, "#0c0d0e"), (0.12, "#030303"), (1, "#070708"));
    private static readonly IBrush GlassPrint = new SolidColorBrush(Color.Parse("#b9bec3"));
    private static readonly IPen Sheen = new Pen(new SolidColorBrush(Color.FromArgb(22, 255, 255, 255)), 0.5);

    // Everything below is in the mockup's panel coordinates, where the
    // display's top left corner is at (158, 16).
    private const double OriginX = 158, OriginY = 16;
    private const double BarX = 216, BarPitch = 5.9, BarW = 4.3, BarH = 5;

    protected override Size MeasureOverride(Size available) => new(DesignWidth, DesignHeight);

    public override void Render(DrawingContext ctx)
    {
        if (Bounds.Width <= 0 || Bounds.Height <= 0) return;
        double k = Math.Min(Bounds.Width / DesignWidth, Bounds.Height / DesignHeight);
        using var _ = ctx.PushTransform(Matrix.CreateTranslation(-OriginX, -OriginY) * Matrix.CreateScale(k, k));

        ctx.DrawRectangle(Surround, null, new Rect(158, 16, 720, 116), 4, 4);
        ctx.DrawRectangle(Glass, null, new Rect(161, 19, 714, 110), 3, 3);
        ctx.DrawLine(Sheen, new Point(165, 19.6), new Point(871, 19.6));
        RetroPaint.Label(ctx, "DUAL FREQUENCY RECEIVE", 796, 31, 5.8, GlassPrint);
        if (!PowerOn) return;

        using var dim = ctx.PushOpacity(Dim ? 0.5 : 1);
        RenderMeters(ctx);
        RenderFilters(ctx);
        RenderAnnunciators(ctx);
        RenderFrequencies(ctx);
        RenderScale(ctx);
    }

    // ---- bar meters ----

    private void RenderMeters(DrawingContext ctx)
    {
        bool tx = Transmitting;
        if (tx)
        {
            RetroPaint.Label(ctx, "PWR", 206, 74, 4.4, VfdBrush);
            double fs = PowerFullScale;
            ScaleMarks(ctx, 66, (5, Watts(fs / 6), false), (10, Watts(fs / 3), false), (20, Watts(fs * 2 / 3), false),
                (28.6, Watts(fs) + "W", false));
        }
        else
        {
            RetroPaint.Label(ctx, "S", 210, 74, 5, VfdBrush);
            ScaleMarks(ctx, 66, (2, "1", false), (6, "3", false), (10, "5", false), (14, "7", false), (17.5, "9", false),
                (21.5, "+20", true), (25.5, "40", true), (29, "60dB", true));
        }
        Bars(ctx, 69, TopMeter, tx ? MeterSegments : 18);

        switch (MidMeterKind)
        {
            case VfdMidMeter.Alc:
                RetroPaint.Label(ctx, "ALC", 206, 91, 4.4, VfdBrush);
                // The ALC zone: a bracket over the segments the meter should stay within.
                var pen = new Pen(VfdBrush, 0.5);
                double x0 = BarX, x1 = BarX + 18 * BarPitch - 1.6;
                ctx.DrawLine(pen, new Point(x0, 81), new Point(x1, 81));
                ctx.DrawLine(pen, new Point(x0, 81), new Point(x0, 83.5));
                ctx.DrawLine(pen, new Point(x1, 81), new Point(x1, 83.5));
                Bars(ctx, 86, MidMeter, 18);
                break;
            case VfdMidMeter.Comp:
                RetroPaint.Label(ctx, "COMP", 204, 91, 4.4, VfdBrush);
                ScaleMarks(ctx, 83, (10, "10", false), (20, "20", false), (28.8, "dB", false));
                Bars(ctx, 86, MidMeter, MeterSegments);
                break;
            default:
                RetroPaint.Label(ctx, "SWR", 206, 91, 4.4, VfdBrush);
                ScaleMarks(ctx, 83, (1, "1", false), (5, "1.5", false), (9, "2", false), (13, "3", false), (29, "∞", true));
                Bars(ctx, 86, MidMeter, 12);
                break;
        }

        RetroPaint.Label(ctx, "SUB", 206, 108, 4.4, VfdBrush);
        ScaleMarks(ctx, 100, (2, "1", false), (10, "5", false), (17.5, "9", false), (25.5, "40", true));
        Bars(ctx, 103, SubMeter, 18);
    }

    private static string Watts(double w) => w >= 10 ? Math.Round(w).ToString("0") : w.ToString("0.#");

    private static void ScaleMarks(DrawingContext ctx, double baseline, params (double Segment, string Text, bool Red)[] marks)
    {
        foreach (var (seg, text, red) in marks)
            RetroPaint.Label(ctx, text, BarX + seg * BarPitch, baseline, 4.4, red ? RedBrush : VfdBrush);
    }

    private static void Bars(DrawingContext ctx, double y, double segments, int redFrom)
    {
        int lit = (int)Math.Round(Math.Clamp(double.IsNaN(segments) ? 0 : segments, 0, MeterSegments));
        for (int i = 0; i < MeterSegments; i++)
        {
            var r = new Rect(BarX + i * BarPitch, y, BarW, BarH);
            if (i >= lit) { ctx.FillRectangle(BarOff, r); continue; }
            var c = i >= redFrom ? Red : Vfd;
            ctx.FillRectangle(new SolidColorBrush(c, 0.16), r.Inflate(1.1));
            ctx.FillRectangle(i >= redFrom ? RedBrush : VfdBrush, r);
        }
    }

    // ---- filters and annunciators ----

    private void RenderFilters(DrawingContext ctx)
    {
        RetroPaint.Label(ctx, "8.83", 404, 72, 4.6, AmberBrush);
        RetroPaint.Label(ctx, Filter1Text ?? "", 404, 80, 5, VfdBrush);
        RetroPaint.Label(ctx, "455", 404, 94, 4.6, AmberBrush);
        RetroPaint.Label(ctx, Filter2Text ?? "", 404, 102, 5, VfdBrush);
    }

    private void RenderAnnunciators(DrawingContext ctx)
    {
        (string Text, bool On, IBrush Lit)[] row =
        [
            ("F.LOCK", FLock, VfdBrush), ("DATA", Data, VfdBrush), ("PRG", Prg, VfdBrush), ("SCAN", Scan, VfdBrush),
            ("M.SCR", MScr, VfdBrush), ("RIT", Rit, AmberBrush), ("XIT", Xit, AmberBrush), ("", Fine, VfdBrush),
            ("M.CH", MCh, VfdBrush),
        ];
        for (int i = 0; i < row.Length; i++)
        {
            double x = 434 + i * 27;
            var brush = row[i].On ? row[i].Lit : Unlit;
            if (row[i].Text.Length > 0) { RetroPaint.Label(ctx, row[i].Text, x, 50, 4.8, brush); continue; }
            // The fine-tuning star, drawn: a font may not have one.
            var pen = new Pen(brush, 0.8, lineCap: PenLineCap.Round);
            for (int a = 0; a < 180; a += 60)
            {
                var p = RetroPaint.Polar(a, 2.1);
                ctx.DrawLine(pen, new Point(x + p.X, 48.3 + p.Y), new Point(x - p.X, 48.3 - p.Y));
            }
        }
    }

    // ---- frequencies ----

    private static string Frequency(long hz)
    {
        hz = Math.Max(0, hz);
        return $"{hz / 1_000_000}.{hz % 1_000_000 / 1000:000}.{hz % 1000 / 10:00}".PadLeft(9);
    }

    private void RenderFrequencies(DrawingContext ctx)
    {
        string? entry = EntryText;
        string main = entry is not null ? (entry.Length == 0 ? "-" : entry).PadLeft(5) + ".00" : Frequency(MainHz);
        Seven(ctx, 424, 58, 15, 27, main.PadLeft(9), Vfd);
        RetroPaint.Label(ctx, "kHz", 594, 85, 5.4, VfdBrush);

        int off = OffsetHz;
        string offset = (off < 0 ? "-" : " ") + (Math.Abs(off) / 1000.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        Seven(ctx, 604, 68, 8, 15, offset, Vfd);
        RetroPaint.Label(ctx, "kHz", 660, 83, 4.8, VfdBrush);

        string? rx = RxVfo;
        (string Name, double Y)[] vfos = [("A", 66), ("B", 78), ("M", 90)];
        foreach (var (name, y) in vfos)
        {
            bool on = rx == name;
            var box = new Rect(676, y - 6, 9, 8);
            if (on) ctx.DrawRectangle(new SolidColorBrush(Vfd, 0.16), null, box.Inflate(1.2), 2, 2);
            ctx.DrawRectangle(on ? VfdBrush : SegmentOff, null, box, 1, 1);
            RetroPaint.Label(ctx, name, 680.5, y + 0.4, 5.4, Ink);
        }
        if (Split) RetroPaint.Label(ctx, "SPLIT", 712, 60, 5.2, RedBrush);
        if (TfWatch) RetroPaint.Label(ctx, "TF-W", 742, 60, 5.2, VfdBrush);

        Seven(ctx, 694, 64, 9.5, 17, Frequency(TxHz), Vfd);
        if (SubOn)
        {
            var box = new Rect(668, 101, 19, 8);
            ctx.DrawRectangle(new SolidColorBrush(Amber, 0.16), null, box.Inflate(1.2), 2, 2);
            ctx.DrawRectangle(AmberBrush, null, box, 1, 1);
            RetroPaint.Label(ctx, "SUB", 677.5, 107.2, 5, Ink);
            Seven(ctx, 694, 94, 9.5, 17, Frequency(SubHz), Amber);
        }
    }

    // The analogue sub-scale: where the frequency sits within its megahertz.
    private void RenderScale(DrawingContext ctx)
    {
        var faint = new SolidColorBrush(Vfd, 0.7);
        for (int i = 0; i <= 100; i++)
        {
            double x = 428 + i * 2.16;
            bool big = i % 10 == 0;
            ctx.FillRectangle(big ? VfdBrush : faint, new Rect(x - 0.2, 113, big ? 0.7 : 0.4, big ? 5 : 2.6));
            if (big) RetroPaint.Label(ctx, (i * 10).ToString(), x, 125, 4.2, VfdBrush);
        }
        double fraction = Math.Max(0, MainHz) % 1_000_000 / 1e6;
        var mark = new Rect(428 + fraction * 216 - 1, 106, 2, 9);
        ctx.FillRectangle(new SolidColorBrush(Red, 0.2), mark.Inflate(1.2));
        ctx.FillRectangle(RedBrush, mark);
    }

    // ---- seven-segment digits ----

    // Segments: a top, b upper right, c lower right, d bottom, e lower left, f upper left, g middle.
    private static string Segments(char ch) => ch switch
    {
        '0' => "abcdef", '1' => "bc", '2' => "abged", '3' => "abgcd", '4' => "fgbc", '5' => "afgcd",
        '6' => "afgedc", '7' => "abc", '8' => "abcdefg", '9' => "abcdfg", '-' => "g", _ => "",
    };

    /// <summary>
    /// Draws <paramref name="text"/> (digits, '-', ' ' and '.') as slanted
    /// seven-segment digits, each w by h, starting at (x, y). Segments that
    /// are off show faintly, as they do behind the glass.
    /// </summary>
    private static void Seven(DrawingContext ctx, double x, double y, double w, double h, string text, Color color)
    {
        double t = w * 0.17;              // segment thickness
        var on = new StreamGeometry();
        var off = new StreamGeometry();
        using (var lit = on.Open())
        using (var dark = off.Open())
        {
            foreach (char ch in text)
            {
                if (ch == '.')
                {
                    Box(lit, x - t * 0.5, y + h - t * 1.1, t * 1.1, t * 1.1);
                    x += t * 2.1;
                    continue;
                }
                string s = Segments(ch);
                double l = x + t / 2, r = x + w - t / 2;                  // the two columns' centre lines
                double top = y + t / 2, mid = y + h / 2, bot = y + h - t / 2;
                Bar(s.Contains('a') ? lit : dark, l, top, r, top, t);
                Bar(s.Contains('g') ? lit : dark, l, mid, r, mid, t);
                Bar(s.Contains('d') ? lit : dark, l, bot, r, bot, t);
                Bar(s.Contains('f') ? lit : dark, l, top, l, mid, t);
                Bar(s.Contains('b') ? lit : dark, r, top, r, mid, t);
                Bar(s.Contains('e') ? lit : dark, l, mid, l, bot, t);
                Bar(s.Contains('c') ? lit : dark, r, mid, r, bot, t);
                x += w * 1.36;
            }
        }
        // Lean the digits 7 degrees, pivoting on their bottom edge.
        const double lean = 0.123;
        using var _ = ctx.PushTransform(new Matrix(1, 0, -lean, 1, lean * (y + h), 0));
        ctx.DrawGeometry(SegmentOff, null, off);
        // The glow of a lit segment: two soft outlines under the segment itself.
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(color, 0.09), t * 1.5, lineJoin: PenLineJoin.Round), on);
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(color, 0.2), t * 0.6, lineJoin: PenLineJoin.Round), on);
        ctx.DrawGeometry(new SolidColorBrush(color), null, on);
    }

    // One segment: a bar between two points with pointed ends, a little
    // short of each so neighbouring segments don't touch.
    private static void Bar(StreamGeometryContext g, double x0, double y0, double x1, double y1, double t)
    {
        double gap = t * 0.14, half = t / 2;
        if (y0 == y1)
        {
            x0 += gap; x1 -= gap;
            g.BeginFigure(new Point(x0, y0), true);
            g.LineTo(new Point(x0 + half, y0 - half));
            g.LineTo(new Point(x1 - half, y0 - half));
            g.LineTo(new Point(x1, y0));
            g.LineTo(new Point(x1 - half, y0 + half));
            g.LineTo(new Point(x0 + half, y0 + half));
        }
        else
        {
            y0 += gap; y1 -= gap;
            g.BeginFigure(new Point(x0, y0), true);
            g.LineTo(new Point(x0 + half, y0 + half));
            g.LineTo(new Point(x0 + half, y1 - half));
            g.LineTo(new Point(x0, y1));
            g.LineTo(new Point(x0 - half, y1 - half));
            g.LineTo(new Point(x0 - half, y0 + half));
        }
        g.EndFigure(true);
    }

    private static void Box(StreamGeometryContext g, double x, double y, double w, double h)
    {
        g.BeginFigure(new Point(x, y), true);
        g.LineTo(new Point(x + w, y));
        g.LineTo(new Point(x + w, y + h));
        g.LineTo(new Point(x, y + h));
        g.EndFigure(true);
    }
}
