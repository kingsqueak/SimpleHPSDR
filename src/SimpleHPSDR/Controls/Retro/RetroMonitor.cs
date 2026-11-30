using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SimpleHPSDR.Controls.Retro;

/// <summary>
/// A small monitor on a short stand, drawn round its child (the retro
/// layout's panadapter) so it looks like a screen sitting on top of the radio.
/// Everything is sized in the panel's units (<see cref="Unit"/> pixels each),
/// so it grows with the panel. The monitor is at most
/// <see cref="MaxFrameWidth"/> wide and no taller than 16:10, centred, with
/// the foot of its stand on the bottom edge of the control.
/// </summary>
public sealed class RetroMonitor : Decorator
{
    public static readonly StyledProperty<double> UnitProperty =
        AvaloniaProperty.Register<RetroMonitor, double>(nameof(Unit), 1);
    public static readonly StyledProperty<double> MaxFrameWidthProperty =
        AvaloniaProperty.Register<RetroMonitor, double>(nameof(MaxFrameWidth), double.PositiveInfinity);
    public static readonly StyledProperty<bool> PowerLitProperty =
        AvaloniaProperty.Register<RetroMonitor, bool>(nameof(PowerLit), true);

    /// <summary>Pixels per panel unit (the panel's scale).</summary>
    public double Unit { get => GetValue(UnitProperty); set => SetValue(UnitProperty, value); }

    /// <summary>The widest the monitor's case may be, in pixels.</summary>
    public double MaxFrameWidth { get => GetValue(MaxFrameWidthProperty); set => SetValue(MaxFrameWidthProperty, value); }

    /// <summary>The power lamp on the chin.</summary>
    public bool PowerLit { get => GetValue(PowerLitProperty); set => SetValue(PowerLitProperty, value); }

    static RetroMonitor()
    {
        AffectsMeasure<RetroMonitor>(UnitProperty, MaxFrameWidthProperty);
        AffectsRender<RetroMonitor>(PowerLitProperty);
    }

    // In panel units.
    private const double Side = 7, Top = 7, Chin = 13, Lip = 2.2;
    private const double NeckHeight = 17, NeckWidth = 46, FootHeight = 6, FootWidth = 150;
    private const double Corner = 6, ScreenAspect = 1.6;

    private static IBrush Solid(string hex) => new SolidColorBrush(Color.Parse(hex));

    private static readonly IBrush Case = RetroPaint.Vertical((0, "#34373b"), (0.08, "#2a2c30"), (1, "#18191b"));
    private static readonly IPen CaseEdge = new Pen(Solid("#0a0a0b"), 1);
    private static readonly IBrush CaseHighlight = Solid("#4a4d52");
    private static readonly IBrush Recess = Solid("#050506");
    private static readonly IBrush Neck = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#141517"), 0), new GradientStop(Color.Parse("#2e3034"), 0.35),
            new GradientStop(Color.Parse("#24262a"), 0.7), new GradientStop(Color.Parse("#111214"), 1),
        },
    };
    private static readonly IBrush NeckShade = RetroPaint.Vertical((0, "#c0000000"), (1, "#00000000"));
    private static readonly IBrush Foot = RetroPaint.Vertical((0, "#3a3d41"), (0.25, "#2a2c30"), (1, "#141517"));
    private static readonly IBrush FootShadow = RetroPaint.Radial(0.5, 0.5, 0.5, (0, "#a0000000"), (1, "#00000000"));

    /// <summary>A faint glare across the glass, for a layer over the picture.</summary>
    public static readonly IBrush Glare = RetroPaint.Diagonal((0, "#12ffffff"), (0.42, "#05ffffff"), (0.43, "#00ffffff"), (1, "#00ffffff"));

    private Rect _case, _screen;

    private double U => Math.Max(0.05, Unit);
    private double StandHeight => (NeckHeight + FootHeight) * U;

    protected override Size MeasureOverride(Size available)
    {
        Child?.Measure(new Size(Math.Max(0, available.Width), Math.Max(0, available.Height)));
        return new Size(0, 0);   // takes the space it's given
    }

    protected override Size ArrangeOverride(Size final)
    {
        double u = U;
        double caseW = Math.Min(final.Width, MaxFrameWidth);
        double screenW = Math.Max(0, caseW - 2 * Side * u);
        double screenH = Math.Max(0, final.Height - StandHeight - (Top + Chin) * u);
        if (screenH > screenW / ScreenAspect) screenH = screenW / ScreenAspect;
        double caseH = screenH + (Top + Chin) * u;
        double x = (final.Width - caseW) / 2, y = final.Height - StandHeight - caseH;
        _case = new Rect(x, y, caseW, caseH);
        _screen = new Rect(x + Side * u, y + Top * u, screenW, screenH);
        Child?.Arrange(_screen);
        return final;
    }

    public override void Render(DrawingContext ctx)
    {
        if (_case.Width <= 0) return;
        double u = U, cx = _case.Center.X, bottom = Bounds.Height;

        // The foot on the radio's lid, with a soft shadow under it.
        var foot = new Rect(cx - FootWidth / 2 * u, bottom - FootHeight * u, FootWidth * u, FootHeight * u);
        ctx.DrawRectangle(FootShadow, null, foot.Inflate(new Thickness(8 * u, 1 * u, 8 * u, 0)));
        ctx.DrawRectangle(Foot, CaseEdge, foot, 2.5 * u, 2.5 * u);
        ctx.FillRectangle(CaseHighlight, new Rect(foot.X + 3 * u, foot.Y + 0.4 * u, foot.Width - 6 * u, 0.6 * u));

        // The neck, a little narrower at the top, darker just under the case.
        var neckTop = _case.Bottom - 2 * u;
        var neck = new StreamGeometry();
        using (var g = neck.Open())
        {
            g.BeginFigure(new Point(cx - NeckWidth / 2 * u * 0.85, neckTop), true);
            g.LineTo(new Point(cx + NeckWidth / 2 * u * 0.85, neckTop));
            g.LineTo(new Point(cx + NeckWidth / 2 * u, foot.Y + 0.5 * u));
            g.LineTo(new Point(cx - NeckWidth / 2 * u, foot.Y + 0.5 * u));
            g.EndFigure(true);
        }
        ctx.DrawGeometry(Neck, null, neck);
        ctx.DrawRectangle(NeckShade, null, new Rect(cx - NeckWidth / 2 * u, neckTop, NeckWidth * u, 4 * u));

        // The case, its top highlight, and the recess round the screen.
        double r = Corner * u;
        ctx.DrawRectangle(Case, CaseEdge, _case, r, r);
        ctx.FillRectangle(CaseHighlight, new Rect(_case.X + r, _case.Y + 0.6 * u, _case.Width - 2 * r, 0.7 * u));
        ctx.DrawRectangle(Recess, null, _screen.Inflate(Lip * u), 2 * u, 2 * u);

        // The chin: the name and a power lamp.
        double chinY = _screen.Bottom + Chin * u / 2 + Lip * u / 2;
        RetroPaint.Label(ctx, "SimpleHPSDR", cx, chinY + 1.8 * u, 5 * u, RetroPaint.LabelBrush, spacing: 0.8 * u);
        var lamp = new Point(_screen.Right - 6 * u, chinY);
        var lampColor = PowerLit ? RetroPaint.LedGreen : RetroPaint.LedOff;
        if (PowerLit)
            ctx.DrawEllipse(new SolidColorBrush(lampColor, 0.25), null, lamp, 3.2 * u, 3.2 * u);
        ctx.DrawEllipse(new SolidColorBrush(lampColor), null, lamp, 1.4 * u, 1.4 * u);
    }

}
