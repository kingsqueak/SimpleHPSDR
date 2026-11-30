using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SimpleHPSDR.Controls.Retro;

/// <summary>
/// The retro panel's metal, drawn in code behind the controls: the cabinet
/// edge, the upper and lower sections, the dividing grooves, the badge, the
/// PHONES and MIC sockets and the bracket round the VOX knobs. It is the full
/// 1100 x 385 panel and takes no input. Positions are the mockup's
/// (retro-view-mockup.html in the vault); the mockup's feet below the cabinet
/// are left off, and the cabinet ends at 385.
/// </summary>
public sealed class RetroFaceplate : Control
{
    public const double PanelWidth = 1100, PanelHeight = 385;

    public static readonly StyledProperty<string?> BadgeTextProperty =
        AvaloniaProperty.Register<RetroFaceplate, string?>(nameof(BadgeText), "SimpleHPSDR");

    public string? BadgeText { get => GetValue(BadgeTextProperty); set => SetValue(BadgeTextProperty, value); }

    static RetroFaceplate()
    {
        AffectsRender<RetroFaceplate>(BadgeTextProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<RetroFaceplate>(false);
    }

    private static IBrush Solid(string hex) => new SolidColorBrush(Color.Parse(hex));

    private static readonly IBrush Cabinet = Solid("#0a0a0b");
    private static readonly IBrush Body = RetroPaint.Vertical((0, "#303236"), (0.5, "#232528"), (1, "#17181a"));
    private static readonly IBrush Upper = RetroPaint.Vertical((0, "#2a2c2f"), (1, "#1e2022"));
    private static readonly IBrush Groove = Solid("#08090a");
    private static readonly IBrush GrooveLight = Solid("#44474b");
    private static readonly IBrush Divider = Solid("#0c0d0e");
    private static readonly IBrush BadgeWell = Solid("#0a0a0b");
    private static readonly IBrush BadgeMetal = RetroPaint.Vertical((0, "#d8dadd"), (1, "#9da1a5"));
    private static readonly IBrush BadgeInk = Solid("#101112");
    private static readonly IPen PhonesRim = new Pen(Solid("#4a4d51"), 1.6);
    private static readonly IPen PhonesHoleRim = new Pen(Solid("#2c2e31"), 1);
    private static readonly IBrush MicShell = Solid("#8e9195");
    private static readonly IPen MicRim = new Pen(Solid("#0a0a0b"), 1.5);
    private static readonly IBrush MicFace = Solid("#111213");
    private static readonly IBrush MicPin = Solid("#c8a54a");
    private static readonly IPen Bracket = new Pen(RetroPaint.LabelBrush, 0.5);

    protected override Size MeasureOverride(Size available) => new(PanelWidth, PanelHeight);

    public override void Render(DrawingContext ctx)
    {
        double sx = Bounds.Width / PanelWidth, sy = Bounds.Height / PanelHeight;
        if (sx <= 0 || sy <= 0) return;
        using var _ = ctx.PushTransform(Matrix.CreateScale(sx, sy));

        // Cabinet and the two sections of the front.
        ctx.DrawRectangle(Cabinet, null, new Rect(2, 4, 1096, 381), 7, 7);
        ctx.DrawRectangle(Body, null, new Rect(5, 7, 1090, 375), 5, 5);
        ctx.DrawRectangle(Upper, null, new Rect(5, 7, 1090, 146), 5, 5);
        ctx.FillRectangle(Groove, new Rect(5, 152, 1090, 2.2));
        ctx.FillRectangle(GrooveLight, new Rect(5, 154.2, 1090, 0.8));
        // Grooves between the groups of controls.
        foreach (var (x, y, h) in new[] { (250.0, 160.0, 220.0), (568, 160, 220), (812, 160, 220), (884, 12, 138) })
            ctx.FillRectangle(Divider, new Rect(x, y, 1, h));

        // The badge.
        ctx.DrawRectangle(BadgeWell, null, new Rect(12, 122, 128, 21), 2, 2);
        ctx.DrawRectangle(BadgeMetal, null, new Rect(14, 124, 124, 17), 1.5, 1.5);
        if (!string.IsNullOrEmpty(BadgeText))
            RetroPaint.Label(ctx, BadgeText, 76, 137, 11.5, BadgeInk, spacing: 1.2);

        // PHONES jack.
        ctx.DrawEllipse(Cabinet, PhonesRim, new Point(40, 272), 11, 11);
        ctx.DrawEllipse(Brushes.Black, PhonesHoleRim, new Point(40, 272), 4.5, 4.5);

        // MIC socket: a metal ring, the insulator and eight pins.
        ctx.DrawEllipse(MicShell, MicRim, new Point(40, 336), 20, 20);
        ctx.DrawEllipse(MicFace, null, new Point(40, 336), 15.5, 15.5);
        for (int i = 0; i < 7; i++)
        {
            double a = i * Math.PI * 2 / 7;
            ctx.DrawEllipse(MicPin, null, new Point(40 + Math.Cos(a) * 9.5, 336 + Math.Sin(a) * 9.5), 1.7, 1.7);
        }
        ctx.DrawEllipse(MicPin, null, new Point(40, 336), 1.7, 1.7);

        // The bracket either side of "VOX" over the DELAY, ANTI and GAIN knobs.
        ctx.DrawLine(Bracket, new Point(322, 337), new Point(346, 337));
        ctx.DrawLine(Bracket, new Point(370, 337), new Point(394, 337));
    }
}
