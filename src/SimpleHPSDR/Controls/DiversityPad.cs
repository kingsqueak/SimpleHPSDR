using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;

namespace SimpleHPSDR.Controls;

/// <summary>
/// The diversity phase and gain pad: a circle with one dot. The dot's angle is
/// the phase (0° at the right, positive anticlockwise, ±180° at the left) and
/// its distance from the centre is the gain (the rim is <see cref="RimGain"/>;
/// the ring at half way is gain 1 when the rim is 2). Drag the dot, or click
/// anywhere, to set both at once. The wheel turns the phase a degree a click,
/// and with Shift held changes the gain by 0.01, for the last bit of a null.
/// A gain above the rim (set with the slider) shows the dot on the rim.
/// </summary>
public sealed class DiversityPad : Control
{
    public static readonly StyledProperty<double> GainProperty =
        AvaloniaProperty.Register<DiversityPad, double>(nameof(Gain), 1.0, defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<double> PhaseDegProperty =
        AvaloniaProperty.Register<DiversityPad, double>(nameof(PhaseDeg), 0.0, defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<double> RimGainProperty =
        AvaloniaProperty.Register<DiversityPad, double>(nameof(RimGain), 2.0);

    public double Gain { get => GetValue(GainProperty); set => SetValue(GainProperty, value); }
    public double PhaseDeg { get => GetValue(PhaseDegProperty); set => SetValue(PhaseDegProperty, value); }
    /// <summary>The gain at the circle's edge.</summary>
    public double RimGain { get => GetValue(RimGainProperty); set => SetValue(RimGainProperty, value); }

    private const double Edge = 18;        // room for the angle labels
    private static readonly Typeface Face = new("Inter");
    private bool _dragging;

    static DiversityPad()
    {
        AffectsRender<DiversityPad>(GainProperty, PhaseDegProperty, RimGainProperty, IsEnabledProperty);
        FocusableProperty.OverrideDefaultValue<DiversityPad>(true);
    }

    private (Point Centre, double Radius) Circle()
    {
        double r = Math.Max(10, Math.Min(Bounds.Width, Bounds.Height) / 2 - Edge);
        return (new Point(Bounds.Width / 2, Bounds.Height / 2), r);
    }

    /// <summary>Where a gain and phase sit on a pad of this size (for tests too).</summary>
    public static Point PointOf(double gain, double phaseDeg, Point centre, double radius, double rimGain)
    {
        double d = Math.Clamp(gain / rimGain, 0, 1) * radius;
        double a = phaseDeg * Math.PI / 180;
        return new Point(centre.X + d * Math.Cos(a), centre.Y - d * Math.Sin(a));
    }

    /// <summary>The gain and phase at a point, to 0.01 and a whole degree.</summary>
    public static (double Gain, double PhaseDeg) ValueAt(Point at, Point centre, double radius, double rimGain)
    {
        double dx = at.X - centre.X, dy = centre.Y - at.Y;
        double gain = Math.Min(Math.Sqrt(dx * dx + dy * dy) / radius, 1) * rimGain;
        double phase = dx == 0 && dy == 0 ? 0 : Math.Atan2(dy, dx) * 180 / Math.PI;
        return (Math.Round(gain, 2), Math.Round(phase));
    }

    private IBrush Brush(string key, string fallback) =>
        this.TryFindResource(key, ActualThemeVariant, out var v) && v is IBrush b ? b : new SolidColorBrush(Color.Parse(fallback));

    public override void Render(DrawingContext g)
    {
        var (c, r) = Circle();
        var field = Brush("ControlBg", "#1F232C");
        var muted = Brush("TextMuted", "#8A93A3");
        var text = Brush("TextMain", "#E6E8EB");
        var accent = Brush("Accent", "#3B82F6");
        var grid = new Pen(muted, 1) { DashStyle = new DashStyle([2, 4], 0) };
        var rim = new Pen(muted, 1.2);
        double opacity = IsEffectivelyEnabled ? 1 : 0.45;
        using var _ = g.PushOpacity(opacity);

        g.DrawEllipse(field, rim, c, r, r);
        // Gain rings at each half, the gain-1 ring solid.
        for (double gain = 0.5; gain < RimGain - 0.01; gain += 0.5)
        {
            double rr = gain / RimGain * r;
            bool unity = Math.Abs(gain - 1) < 0.01;
            g.DrawEllipse(null, unity ? rim : grid, c, rr, rr);
            if (unity) Label(g, "1", new Point(c.X + rr * 0.7071 + 7, c.Y - rr * 0.7071 - 7), muted, 10);
        }
        // A spoke every 30°, the four main ones labelled outside the rim.
        for (int deg = 0; deg < 360; deg += 30)
        {
            double a = deg * Math.PI / 180;
            var dir = new Vector(Math.Cos(a), -Math.Sin(a));
            bool main = deg % 90 == 0;
            g.DrawLine(main ? rim : grid, main ? c : c + dir * (r * 0.25), c + dir * r);
            if (main) Label(g, deg switch { 0 => "0°", 90 => "90°", 180 => "±180°", _ => "-90°" }, c + dir * (r + 10), muted, 10,
                deg == 0 ? -1 : deg == 180 ? 1 : 0);
        }

        var dot = PointOf(Gain, PhaseDeg, c, r, RimGain);
        g.DrawLine(new Pen(accent, 2), c, dot);
        g.DrawEllipse(accent, new Pen(text, 1.5), dot, 7, 7);
        g.DrawEllipse(text, null, c, 2, 2);
    }

    // side: -1 keeps the label left of the point (inside the control), 1 right of it, 0 centred.
    private static void Label(DrawingContext g, string s, Point at, IBrush brush, double size, int side = 0)
    {
        var ft = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, brush);
        double x = side < 0 ? at.X - ft.Width + 8 : side > 0 ? at.X - 8 : at.X - ft.Width / 2;
        double y = side == 0 ? at.Y - ft.Height / 2 : at.Y - ft.Height - 2;
        g.DrawText(ft, new Point(x, y));
    }

    private void Take(Point at)
    {
        var (c, r) = Circle();
        var (gain, phase) = ValueAt(at, c, r, RimGain);
        SetCurrentValue(GainProperty, gain);
        SetCurrentValue(PhaseDegProperty, phase);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        Focus();
        _dragging = true;
        e.Pointer.Capture(this);
        Take(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragging) Take(e.GetPosition(this));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_dragging) return;
        _dragging = false;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragging = false;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        // Shift turns a mouse wheel into a sideways scroll on macOS.
        double delta = e.Delta.Y != 0 ? e.Delta.Y : e.Delta.X;
        if (delta == 0) return;
        int step = delta > 0 ? 1 : -1;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            SetCurrentValue(GainProperty, Math.Round(Math.Clamp(Gain + step * 0.01, 0, Math.Max(RimGain, Gain)), 2));
        else
            SetCurrentValue(PhaseDegProperty, Wrap(Math.Round(PhaseDeg) + step));
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.Key)
        {
            case Key.Left: SetCurrentValue(PhaseDegProperty, Wrap(Math.Round(PhaseDeg) + 1)); break;
            case Key.Right: SetCurrentValue(PhaseDegProperty, Wrap(Math.Round(PhaseDeg) - 1)); break;
            case Key.Up: SetCurrentValue(GainProperty, Math.Round(Math.Min(Gain + 0.01, Math.Max(RimGain, Gain)), 2)); break;
            case Key.Down: SetCurrentValue(GainProperty, Math.Round(Math.Max(Gain - 0.01, 0), 2)); break;
            default: return;
        }
        e.Handled = true;
    }

    /// <summary>Keep a phase within -180..180, going round at the ends.</summary>
    public static double Wrap(double deg) => deg > 180 ? deg - 360 : deg < -180 ? deg + 360 : deg;
}
