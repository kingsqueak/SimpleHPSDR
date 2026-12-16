using System.Globalization;
using Avalonia;
using Avalonia.Media;

namespace SimpleHPSDR.Controls.Retro;

/// <summary>
/// Colours, brushes and the label text shared by the retro panel's controls.
/// Everything is in panel units: the panel is a fixed 1100 x 385 canvas inside
/// a Viewbox, so one unit is one pixel only when the window is 1100 wide.
/// </summary>
internal static class RetroPaint
{
    public static readonly Color LabelColor = Color.Parse("#c3c7cb");
    public static readonly IBrush LabelBrush = new SolidColorBrush(LabelColor);
    public static readonly IBrush KeyTextBrush = new SolidColorBrush(Color.Parse("#eceef0"));
    public static readonly IBrush FocusBrush = new SolidColorBrush(Color.Parse("#7fc4ff"));
    public static readonly Color LedGreen = Color.Parse("#6bf582");
    /// <summary>Chosen, but not working in this mode.</summary>
    public static readonly Color LedDim = Color.Parse("#2f6b3b");
    public static readonly Color LedOff = Color.Parse("#18221a");

    // The panel lettering: the app's Inter, semi-bold, drawn a little narrow
    // so it reads like the condensed lettering on a front panel. Inter ships
    // with the app, so the panel looks the same on every platform.
    public static readonly Typeface LabelFace = new("Inter", FontStyle.Normal, FontWeight.SemiBold);
    public static readonly Typeface ItalicFace = new("Inter", FontStyle.Italic, FontWeight.SemiBold);
    public const double Squeeze = 0.93;

    public static LinearGradientBrush Vertical(params (double At, string Hex)[] stops) =>
        Linear(new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(0, 1, RelativeUnit.Relative), stops);

    public static LinearGradientBrush Diagonal(params (double At, string Hex)[] stops) =>
        Linear(new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(1, 1, RelativeUnit.Relative), stops);

    private static LinearGradientBrush Linear(RelativePoint from, RelativePoint to, (double At, string Hex)[] stops)
    {
        var b = new LinearGradientBrush { StartPoint = from, EndPoint = to };
        foreach (var (at, hex) in stops) b.GradientStops.Add(new GradientStop(Color.Parse(hex), at));
        return b;
    }

    /// <summary>A radial gradient whose centre and radius are fractions of the shape's box.</summary>
    public static RadialGradientBrush Radial(double cx, double cy, double r, params (double At, string Hex)[] stops)
    {
        var b = new RadialGradientBrush
        {
            Center = new RelativePoint(cx, cy, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(cx, cy, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(r, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(r, RelativeUnit.Relative),
        };
        foreach (var (at, hex) in stops) b.GradientStops.Add(new GradientStop(Color.Parse(hex), at));
        return b;
    }

    public static FormattedText Text(string s, double size, IBrush brush, Typeface? face = null) =>
        new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face ?? LabelFace, size, brush);

    /// <summary>
    /// Draws a label with its baseline at <paramref name="baselineY"/>.
    /// <paramref name="anchor"/> is -1 for text starting at x, 0 for centred on x, 1 for ending at x.
    /// </summary>
    public static void Label(DrawingContext ctx, string s, double x, double baselineY, double size,
        IBrush? brush = null, int anchor = 0, Typeface? face = null, double spacing = 0)
    {
        if (string.IsNullOrEmpty(s)) return;
        if (spacing > 0) { Spaced(ctx, s, x, baselineY, size, brush ?? LabelBrush, anchor, face, spacing); return; }
        var ft = Text(s, size, brush ?? LabelBrush, face);
        double w = ft.WidthIncludingTrailingWhitespace * Squeeze;
        double left = anchor < 0 ? x : anchor > 0 ? x - w : x - w / 2;
        using (ctx.PushTransform(Matrix.CreateScale(Squeeze, 1) * Matrix.CreateTranslation(left, baselineY - ft.Baseline)))
            ctx.DrawText(ft, default);
    }

    // Letter-spaced lettering (the badge, DIGITAL): one character at a time,
    // with `spacing` panel units added after each, as CSS letter-spacing does.
    private static void Spaced(DrawingContext ctx, string s, double x, double baselineY, double size,
        IBrush brush, int anchor, Typeface? face, double spacing)
    {
        var glyphs = new FormattedText[s.Length];
        double w = 0;
        for (int i = 0; i < s.Length; i++)
        {
            glyphs[i] = Text(s[i].ToString(), size, brush, face);
            w += glyphs[i].WidthIncludingTrailingWhitespace * Squeeze + spacing;
        }
        double left = anchor < 0 ? x : anchor > 0 ? x - w : x - w / 2;
        foreach (var ft in glyphs)
        {
            using (ctx.PushTransform(Matrix.CreateScale(Squeeze, 1) * Matrix.CreateTranslation(left, baselineY - ft.Baseline)))
                ctx.DrawText(ft, default);
            left += ft.WidthIncludingTrailingWhitespace * Squeeze + spacing;
        }
    }

    public static Point Polar(double degreesFromTop, double radius)
    {
        double a = (degreesFromTop - 90) * Math.PI / 180;
        return new Point(Math.Cos(a) * radius, Math.Sin(a) * radius);
    }
}
