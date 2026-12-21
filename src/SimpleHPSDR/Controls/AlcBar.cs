using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SimpleHPSDR.Controls;

/// <summary>
/// The ALC meter: one bar of how hard the ALC is being driven, on one dB scale
/// with a mark at 0 dB, the ALC's threshold. It grows from the left in green
/// up to the mark; drive past the threshold carries on beyond the mark in
/// amber (red past <see cref="OverAt"/>), and that length is the gain the ALC
/// is taking off. All values are fractions (0 to 1) of their own zone:
/// <see cref="Level"/> of the part left of the mark, <see cref="Reduction"/>
/// and <see cref="ReductionPeak"/> of the part right of it.
/// </summary>
public sealed class AlcBar : Control
{
    public static readonly StyledProperty<double> LevelProperty =
        AvaloniaProperty.Register<AlcBar, double>(nameof(Level));
    public static readonly StyledProperty<double> ReductionProperty =
        AvaloniaProperty.Register<AlcBar, double>(nameof(Reduction));
    public static readonly StyledProperty<double> ReductionPeakProperty =
        AvaloniaProperty.Register<AlcBar, double>(nameof(ReductionPeak));
    public static readonly StyledProperty<double> OverAtProperty =
        AvaloniaProperty.Register<AlcBar, double>(nameof(OverAt), 0.5);

    public double Level { get => GetValue(LevelProperty); set => SetValue(LevelProperty, value); }
    public double Reduction { get => GetValue(ReductionProperty); set => SetValue(ReductionProperty, value); }
    public double ReductionPeak { get => GetValue(ReductionPeakProperty); set => SetValue(ReductionPeakProperty, value); }
    /// <summary>Where the reduction turns red, as a fraction of its zone.</summary>
    public double OverAt { get => GetValue(OverAtProperty); set => SetValue(OverAtProperty, value); }

    /// <summary>Where the 0 dB mark sits, as a fraction of the bar's width.</summary>
    public const double ThresholdAt = 0.6;

    private static readonly IBrush Green = new SolidColorBrush(Color.Parse("#3DD68C"));
    private static readonly IBrush Amber = new SolidColorBrush(Color.Parse("#F5A524"));
    private static readonly IBrush Red = new SolidColorBrush(Color.Parse("#E5484D"));

    static AlcBar()
    {
        AffectsRender<AlcBar>(LevelProperty, ReductionProperty, ReductionPeakProperty, OverAtProperty);
    }

    public AlcBar() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();

    private IBrush Themed(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var v) && v is IBrush b ? b : Brushes.Gray;

    public override void Render(DrawingContext ctx)
    {
        var r = new Rect(Bounds.Size);
        if (r.Width < 8) return;
        const double radius = 3;
        ctx.DrawRectangle(Themed("MeterTrack"), null, r, radius, radius);

        double mark = Math.Round(r.Width * ThresholdAt);
        double level = mark * Math.Clamp(Level, 0, 1);
        if (level > 0)
            using (ctx.PushClip(new Rect(0, 0, level, r.Height)))
                ctx.DrawRectangle(Green, null, r, radius, radius);

        // Over the threshold: on past the mark, as far as the ALC is turning it down.
        double from = mark + 2, zone = r.Width - from;
        double gr = zone * Math.Clamp(Reduction, 0, 1);
        if (gr > 0)
        {
            double over = zone * Math.Clamp(OverAt, 0, 1);
            using (ctx.PushClip(new Rect(from, 0, Math.Min(gr, over), r.Height)))
                ctx.DrawRectangle(Amber, null, new Rect(from - radius, 0, zone + radius, r.Height), radius, radius);
            if (gr > over)
                using (ctx.PushClip(new Rect(from + over, 0, gr - over, r.Height)))
                    ctx.DrawRectangle(Red, null, new Rect(from - radius, 0, zone + radius, r.Height), radius, radius);
        }
        if (ReductionPeak > 0)
        {
            double x = Math.Round(from + zone * Math.Clamp(ReductionPeak, 0, 1));
            ctx.FillRectangle(Themed("MeterPeak"), new Rect(Math.Clamp(x - 1, from, r.Width - 2), 0, 2, r.Height));
        }

        // The threshold, 0 dB into the ALC: taller than the bar, so it reads as
        // a fixed point on the scale and not as the peak mark.
        ctx.FillRectangle(Themed("TextMain"), new Rect(mark, -3, 2, r.Height + 6));
    }
}
