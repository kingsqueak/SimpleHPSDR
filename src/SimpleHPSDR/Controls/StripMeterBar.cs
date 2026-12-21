using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SimpleHPSDR.Controls;

/// <summary>How a <see cref="StripMeterBar"/> draws its value.</summary>
public enum MeterBarKind
{
    /// <summary>A level growing from the left: green, orange from WarnAt, red from OverAt.</summary>
    Level,
    /// <summary>Gain reduction growing leftwards from the right end, in amber.</summary>
    Reduction,
    /// <summary>Zero in the middle: gain added to the right in green, gain taken away to the left in amber.</summary>
    Bipolar,
}

/// <summary>
/// A small bar for one of the extra meters. Value is a fraction of the scale:
/// 0 to 1, or -1 to 1 for <see cref="MeterBarKind.Bipolar"/>.
/// </summary>
public sealed class StripMeterBar : Control
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<StripMeterBar, double>(nameof(Value));
    public static readonly StyledProperty<MeterBarKind> KindProperty =
        AvaloniaProperty.Register<StripMeterBar, MeterBarKind>(nameof(Kind));
    public static readonly StyledProperty<double> WarnAtProperty =
        AvaloniaProperty.Register<StripMeterBar, double>(nameof(WarnAt), 2);
    public static readonly StyledProperty<double> OverAtProperty =
        AvaloniaProperty.Register<StripMeterBar, double>(nameof(OverAt), 2);

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public MeterBarKind Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }
    /// <summary>Above 1: the bar never turns orange.</summary>
    public double WarnAt { get => GetValue(WarnAtProperty); set => SetValue(WarnAtProperty, value); }
    /// <summary>Above 1: the bar never turns red.</summary>
    public double OverAt { get => GetValue(OverAtProperty); set => SetValue(OverAtProperty, value); }

    private static readonly IBrush Green = new SolidColorBrush(Color.Parse("#3DD68C"));
    private static readonly IBrush Amber = new SolidColorBrush(Color.Parse("#F5A524"));
    private static readonly IBrush Red = new SolidColorBrush(Color.Parse("#E5484D"));

    static StripMeterBar()
    {
        AffectsRender<StripMeterBar>(ValueProperty, KindProperty, WarnAtProperty, OverAtProperty);
    }

    public StripMeterBar() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();

    private IBrush Themed(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var v) && v is IBrush b ? b : Brushes.Gray;

    public override void Render(DrawingContext ctx)
    {
        var r = new Rect(Bounds.Size);
        if (r.Width < 4) return;
        const double radius = 2;
        ctx.DrawRectangle(Themed("MeterTrack"), null, r, radius, radius);
        double v = double.IsFinite(Value) ? Value : 0;

        void Fill(IBrush brush, double from, double to)
        {
            if (to <= from) return;
            using (ctx.PushClip(new Rect(from, 0, to - from, r.Height)))
                ctx.DrawRectangle(brush, null, r, radius, radius);
        }

        switch (Kind)
        {
            case MeterBarKind.Level:
            {
                double w = r.Width * Math.Clamp(v, 0, 1);
                double warn = r.Width * Math.Clamp(WarnAt, 0, 1), over = r.Width * Math.Clamp(Math.Max(OverAt, WarnAt), 0, 1);
                Fill(Green, 0, Math.Min(w, warn));
                Fill(Amber, warn, Math.Min(w, over));
                Fill(Red, over, w);
                break;
            }
            case MeterBarKind.Reduction:
                Fill(Amber, r.Width * (1 - Math.Clamp(v, 0, 1)), r.Width);
                break;
            case MeterBarKind.Bipolar:
            {
                double mid = Math.Round(r.Width / 2);
                v = Math.Clamp(v, -1, 1);
                if (v > 0) Fill(Green, mid, mid + (r.Width - mid) * v);
                else Fill(Amber, mid + mid * v, mid);
                ctx.FillRectangle(Themed("TextMuted"), new Rect(mid, 0, 1, r.Height));
                break;
            }
        }
    }
}
