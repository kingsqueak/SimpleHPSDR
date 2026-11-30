using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Rendering;

namespace SimpleHPSDR.Controls.Retro;

public enum RetroKnobKind
{
    /// <summary>Turns between two end stops; <see cref="RetroKnob.Value"/> follows it.</summary>
    Pot,
    /// <summary>Turns for ever; only <see cref="RetroKnob.Turned"/> says what happened.</summary>
    Encoder,
    /// <summary>Clicks between the named <see cref="RetroKnob.Positions"/>.</summary>
    Switch,
}

/// <summary>What is printed on the panel round an encoder.</summary>
public enum RetroKnobSurround
{
    None,
    /// <summary>An arc with an arrowhead at each end (TX VFO/SUB, RIT/XIT).</summary>
    Arrows,
    /// <summary>Marks with no numbers (M.CH/VFO.CH).</summary>
    Ticks,
}

/// <summary>
/// A front-panel knob for the retro view, drawn in code. The control's box is
/// the knob itself (its radius is half the box); the scale marks and position
/// names are drawn outside the box, so place it by the knob's centre.
/// Turn it with the wheel, by dragging up (clockwise) or down, or with the
/// arrow keys. A dual knob is two of these on the same centre: the outer one
/// with <see cref="IsRing"/>, the inner one, about 0.6 of its size, with
/// <see cref="IsInner"/>.
/// </summary>
public sealed class RetroKnob : Control, ICustomHitTest
{
    public static readonly StyledProperty<RetroKnobKind> KindProperty =
        AvaloniaProperty.Register<RetroKnob, RetroKnobKind>(nameof(Kind));
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<RetroKnob, double>(nameof(Value), 5, defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<double> MinimumProperty =
        AvaloniaProperty.Register<RetroKnob, double>(nameof(Minimum), 0);
    public static readonly StyledProperty<double> MaximumProperty =
        AvaloniaProperty.Register<RetroKnob, double>(nameof(Maximum), 10);
    public static readonly StyledProperty<double> StepProperty =
        AvaloniaProperty.Register<RetroKnob, double>(nameof(Step), 0);
    public static readonly StyledProperty<string?> PositionsProperty =
        AvaloniaProperty.Register<RetroKnob, string?>(nameof(Positions));
    public static readonly StyledProperty<int> SelectedIndexProperty =
        AvaloniaProperty.Register<RetroKnob, int>(nameof(SelectedIndex), defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<double> StartAngleProperty =
        AvaloniaProperty.Register<RetroKnob, double>(nameof(StartAngle), -60);
    public static readonly StyledProperty<double> StepAngleProperty =
        AvaloniaProperty.Register<RetroKnob, double>(nameof(StepAngle), 40);
    public static readonly StyledProperty<bool> IsRingProperty =
        AvaloniaProperty.Register<RetroKnob, bool>(nameof(IsRing));
    public static readonly StyledProperty<bool> IsInnerProperty =
        AvaloniaProperty.Register<RetroKnob, bool>(nameof(IsInner));
    public static readonly StyledProperty<bool> IsDialProperty =
        AvaloniaProperty.Register<RetroKnob, bool>(nameof(IsDial));
    public static readonly StyledProperty<bool> IsPointerProperty =
        AvaloniaProperty.Register<RetroKnob, bool>(nameof(IsPointer));
    public static readonly StyledProperty<RetroKnobSurround> SurroundProperty =
        AvaloniaProperty.Register<RetroKnob, RetroKnobSurround>(nameof(Surround));
    public static readonly StyledProperty<string?> EndLabelsProperty =
        AvaloniaProperty.Register<RetroKnob, string?>(nameof(EndLabels));

    public RetroKnobKind Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }
    /// <summary>A pot's setting, between <see cref="Minimum"/> and <see cref="Maximum"/>.
    /// Setting it from outside (a binding, CAT) turns the knob.</summary>
    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Minimum { get => GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    /// <summary>What one click adds to a pot. 0 (the default) means a fortieth of the travel.</summary>
    public double Step { get => GetValue(StepProperty); set => SetValue(StepProperty, value); }
    /// <summary>A switch's position names, separated by commas: "OFF,AUTO,FAST,MID,SLOW".</summary>
    public string? Positions { get => GetValue(PositionsProperty); set => SetValue(PositionsProperty, value); }
    /// <summary>Which of a switch's positions it points at.</summary>
    public int SelectedIndex { get => GetValue(SelectedIndexProperty); set => SetValue(SelectedIndexProperty, value); }
    /// <summary>Where a switch's first position is, in degrees clockwise from straight up.</summary>
    public double StartAngle { get => GetValue(StartAngleProperty); set => SetValue(StartAngleProperty, value); }
    /// <summary>Degrees between a switch's positions.</summary>
    public double StepAngle { get => GetValue(StepAngleProperty); set => SetValue(StepAngleProperty, value); }
    /// <summary>The outer half of a dual knob: a ring with a short mark, no cap.</summary>
    public bool IsRing { get => GetValue(IsRingProperty); set => SetValue(IsRingProperty, value); }
    /// <summary>The inner half of a dual knob: no bezel and no scale of its own.</summary>
    public bool IsInner { get => GetValue(IsInnerProperty); set => SetValue(IsInnerProperty, value); }
    /// <summary>The big main tuning knob: rubber grip, metal face and a finger dimple.</summary>
    public bool IsDial { get => GetValue(IsDialProperty); set => SetValue(IsDialProperty, value); }
    /// <summary>A pointer knob: a round base with a raised bar across it (the ATT switch).</summary>
    public bool IsPointer { get => GetValue(IsPointerProperty); set => SetValue(IsPointerProperty, value); }
    /// <summary>The printing round an encoder.</summary>
    public RetroKnobSurround Surround { get => GetValue(SurroundProperty); set => SetValue(SurroundProperty, value); }
    /// <summary>Two words, separated by a comma, printed at a pot's end stops in
    /// place of the numbers: "NARROW,NORMAL". The scale then has marks only.</summary>
    public string? EndLabels { get => GetValue(EndLabelsProperty); set => SetValue(EndLabelsProperty, value); }

    /// <summary>Raised on every turn, with the clicks turned: clockwise positive.
    /// It is the only output of an encoder; pots and switches raise it as well,
    /// after their value has moved.</summary>
    public event EventHandler<int>? Turned;

    /// <summary>Pointer travel, in screen pixels, that makes one click of a drag.</summary>
    public const double DragPixelsPerClick = 4;

    static RetroKnob()
    {
        AffectsRender<RetroKnob>(KindProperty, ValueProperty, MinimumProperty, MaximumProperty, PositionsProperty,
            SelectedIndexProperty, StartAngleProperty, StepAngleProperty, IsRingProperty, IsInnerProperty, IsDialProperty,
            IsPointerProperty, SurroundProperty, EndLabelsProperty, IsFocusedProperty);
        FocusableProperty.OverrideDefaultValue<RetroKnob>(true);
    }

    public RetroKnob() => Cursor = new Cursor(StandardCursorType.SizeNorthSouth);

    private static readonly IBrush Bezel = new SolidColorBrush(Color.Parse("#090a0b"));
    private static readonly IBrush Body = RetroPaint.Radial(0.35, 0.3, 0.85, (0, "#63676c"), (0.55, "#2c2e31"), (1, "#0e0f10"));
    private static readonly IBrush Cap = RetroPaint.Diagonal((0, "#54585c"), (1, "#1b1c1e"));
    private static readonly IBrush Pointer = new SolidColorBrush(Color.Parse("#f4f4f4"));
    private static readonly IPen Rim = new Pen(new SolidColorBrush(Color.Parse("#040404")), 0.8);
    private static readonly IPen CapRim = new Pen(new SolidColorBrush(Color.Parse("#070707")), 0.6);
    private static readonly IPen FocusPen = new Pen(RetroPaint.FocusBrush, 1.2);
    private static readonly IPen Knurl = new Pen(new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), 0.9);
    private static readonly IPen TickMajor = new Pen(RetroPaint.LabelBrush, 0.9);
    private static readonly IPen TickMinor = new Pen(RetroPaint.LabelBrush, 0.5);

    // What makes the knobs stand off the panel: a soft shadow below each, the
    // light catching the top left of the body, and a bright metal collar under
    // the encoders.
    private static readonly IBrush Shadow = RetroPaint.Radial(0.5, 0.5, 0.5, (0.55, "#b0000000"), (1, "#00000000"));
    private static readonly IPen Glint = new Pen(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 0.7, lineCap: PenLineCap.Round);
    private static readonly IBrush Collar = RetroPaint.Diagonal((0, "#f0f1f2"), (0.45, "#9a9ea2"), (0.6, "#d6d8da"), (1, "#55585c"));
    private static readonly IPen CollarRim = new Pen(new SolidColorBrush(Color.Parse("#111213")), 0.4);
    private static readonly IBrush PointerBase = RetroPaint.Radial(0.4, 0.35, 0.8, (0, "#3a3d41"), (1, "#111213"));
    private static readonly IBrush PointerBar = RetroPaint.Vertical((0, "#5a5e63"), (0.5, "#2e3033"), (1, "#1a1b1d"));
    private static readonly IPen Print = new Pen(RetroPaint.LabelBrush, 0.7, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);

    /// <summary>Knobs smaller than this (the row under the VOX bracket) have no
    /// scale printed round them, as on the radio.</summary>
    private const double SmallRadius = 10;

    private static readonly IBrush DialWell = new SolidColorBrush(Color.Parse("#060607"));
    private static readonly IBrush DialGrip = RetroPaint.Radial(0.5, 0.5, 0.5, (0.72, "#050505"), (0.86, "#34373a"), (1, "#0b0b0c"));
    private static readonly IBrush DialGap = new SolidColorBrush(Color.Parse("#0b0b0c"));
    private static readonly IBrush DialFace = RetroPaint.Radial(0.4, 0.32, 0.8, (0, "#a4a8ac"), (0.6, "#6f7377"), (1, "#44474a"));
    private static readonly IPen DialFaceRim = new Pen(new SolidColorBrush(Color.Parse("#2a2c2e")), 1);
    private static readonly IPen DialKnurl = new Pen(new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)), 1.5);
    private static readonly IPen SpinLight = new Pen(new SolidColorBrush(Color.FromArgb(9, 255, 255, 255)), 0.5);
    private static readonly IPen SpinDark = new Pen(new SolidColorBrush(Color.FromArgb(9, 0, 0, 0)), 0.5);
    private static readonly IBrush Dimple = RetroPaint.Radial(0.6, 0.65, 0.75, (0, "#8a8d91"), (0.7, "#5b5e62"), (1, "#3c3e41"));
    private static readonly IPen DimpleRim = new Pen(new SolidColorBrush(Color.Parse("#2e3033")), 1);

    private double _encoderAngle;
    private bool _drag;
    private double _lastY, _dragAcc;
    private bool _focusByPointer;
    private bool _tipOff;

    // The focus ring is for the keyboard: a knob that was clicked doesn't show it.
    private bool ShowFocus => IsFocused && !_focusByPointer;

    private double Radius => Math.Min(Bounds.Width, Bounds.Height) / 2;

    private string[] PositionNames =>
        string.IsNullOrEmpty(Positions) ? [] : Positions.Split(',', StringSplitOptions.TrimEntries);

    private double StepSize => Step > 0 ? Step : (Maximum - Minimum) / 40;

    /// <summary>Where the mark points, in degrees clockwise from straight up.</summary>
    private double Angle => Kind switch
    {
        RetroKnobKind.Pot => Maximum > Minimum
            ? -135 + 270 * (Math.Clamp(Value, Minimum, Maximum) - Minimum) / (Maximum - Minimum) : -135,
        RetroKnobKind.Switch => StartAngle + StepAngle * SelectedIndex,
        _ => _encoderAngle,
    };

    // Only the knob itself takes the pointer, so the inner half of a dual knob
    // doesn't cover the ring with the corners of its box.
    public bool HitTest(Point point)
    {
        double r = Radius, dx = point.X - Bounds.Width / 2, dy = point.Y - Bounds.Height / 2;
        return dx * dx + dy * dy <= r * r;
    }

    protected override Size MeasureOverride(Size available) => new(42, 42);

    public override void Render(DrawingContext ctx)
    {
        double r = Radius;
        if (r <= 0) return;
        using var _ = ctx.PushTransform(Matrix.CreateTranslation(Bounds.Width / 2, Bounds.Height / 2));
        if (IsDial) { RenderDial(ctx, r); return; }

        bool small = r < SmallRadius, encoder = Kind == RetroKnobKind.Encoder;
        // The shadow falls below the knob; an inner knob throws a short one on its ring.
        double reach = IsInner ? r * 1.25 : r + 5;
        ctx.DrawEllipse(Shadow, null, new Point(0, IsInner ? r * 0.12 : r * 0.16), reach, reach);
        if (!IsInner)
        {
            ctx.DrawEllipse(Bezel, null, default, r + 2.6, r + 2.6);
            if (Kind == RetroKnobKind.Pot && !small) RenderScale(ctx, r, EndLabels);
            if (Kind == RetroKnobKind.Switch) RenderPositions(ctx, r);
            if (encoder)
            {
                RenderSurround(ctx, r, Surround);
                ctx.DrawEllipse(Collar, CollarRim, default, r + 2.2, r + 2.2);
            }
        }

        if (IsPointer) { RenderPointer(ctx, r); return; }

        // An encoder's body is a little smaller, so its collar shows all round.
        double rb = encoder ? r - 0.6 : r;
        ctx.DrawEllipse(Body, ShowFocus ? FocusPen : Rim, default, rb, rb);
        // The knurled edge: short dark flutes all the way round.
        int flutes = Math.Max(16, (int)(rb * 2.6));
        for (int i = 0; i < flutes; i++)
        {
            double a = 360.0 * i / flutes;
            ctx.DrawLine(Knurl, RetroPaint.Polar(a, rb - 0.3), RetroPaint.Polar(a, rb - 2.3));
        }
        // Light on the top left shoulder.
        if (!small) ctx.DrawGeometry(null, Glint, Arc(-75, -15, rb - 2.9));

        // The cap is lit from the top left and stays put; only the mark turns.
        if (!IsRing) ctx.DrawEllipse(Cap, CapRim, default, rb * 0.72, rb * 0.72);
        using (ctx.PushTransform(Matrix.CreateRotation(Angle * Math.PI / 180)))
        {
            if (IsRing)
                ctx.FillRectangle(Pointer, new Rect(-1, -r + 0.8, 2, r * 0.32));
            else if (small)
                ctx.FillRectangle(Pointer, new Rect(-0.8, -rb * 0.92, 1.6, rb * 0.62), 0.7f);
            else
                ctx.FillRectangle(Pointer, new Rect(-0.9, -rb * 0.96, 1.8, rb * 0.6), 0.8f);
        }
    }

    // A pointer knob: a low round base and a bar across it that carries the mark.
    private void RenderPointer(DrawingContext ctx, double r)
    {
        ctx.DrawEllipse(PointerBase, ShowFocus ? FocusPen : Rim, default, r, r);
        using (ctx.PushTransform(Matrix.CreateRotation(Angle * Math.PI / 180)))
        {
            double half = r * 0.3;
            var bar = new Rect(-half, -r * 1.04, half * 2, r * 2.08);
            ctx.DrawRectangle(Shadow, null, bar.Inflate(1.4), half, half);
            ctx.DrawRectangle(PointerBar, CapRim, bar, half * 0.7, half * 0.7);
            ctx.FillRectangle(Pointer, new Rect(-0.8, -r * 0.98, 1.6, r * 0.8), 0.7f);
        }
    }

    private static StreamGeometry Arc(double fromDeg, double toDeg, double radius)
    {
        var g = new StreamGeometry();
        using var c = g.Open();
        c.BeginFigure(RetroPaint.Polar(fromDeg, radius), false);
        c.ArcTo(RetroPaint.Polar(toDeg, radius), new Size(radius, radius), 0, Math.Abs(toDeg - fromDeg) > 180,
            toDeg > fromDeg ? SweepDirection.Clockwise : SweepDirection.CounterClockwise);
        c.EndFigure(false);
        return g;
    }

    // The printing round an encoder: an arc with an arrowhead at each end, or
    // marks without numbers.
    private static void RenderSurround(DrawingContext ctx, double r, RetroKnobSurround surround)
    {
        if (surround == RetroKnobSurround.Ticks)
        {
            for (int i = 0; i <= 10; i++)
            {
                double a = -135 + 27 * i;
                ctx.DrawLine(i % 5 == 0 ? TickMajor : TickMinor, RetroPaint.Polar(a, r + 4.4), RetroPaint.Polar(a, r + 7.6));
            }
            return;
        }
        if (surround != RetroKnobSurround.Arrows) return;
        const double span = 58;
        double ra = r + 6;
        ctx.DrawGeometry(null, Print, Arc(-span, span, ra));
        foreach (int side in new[] { -1, 1 })
        {
            // The head points along the arc, away from the top.
            var tip = RetroPaint.Polar(side * span, ra);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(RetroPaint.Polar(side * (span - 9), ra + 2.4), false);
                c.LineTo(tip);
                c.LineTo(RetroPaint.Polar(side * (span - 9), ra - 2.4));
                c.EndFigure(false);
            }
            ctx.DrawGeometry(null, Print, g);
        }
    }

    // A pot's scale: eleven marks, 0 to 10, over 270 degrees. The numbers
    // are the panel's, whatever range the value really has.
    private static void RenderScale(DrawingContext ctx, double r, string? endLabels)
    {
        string[]? ends = string.IsNullOrEmpty(endLabels) ? null : endLabels.Split(',', StringSplitOptions.TrimEntries);
        for (int i = 0; i <= 10; i++)
        {
            double a = -135 + 27 * i;
            ctx.DrawLine(i % 2 == 0 ? TickMajor : TickMinor, RetroPaint.Polar(a, r + 4), RetroPaint.Polar(a, r + 7));
            if (ends is null && i % 2 == 0 && r > 12)
            {
                var p = RetroPaint.Polar(a, r + 11.5);
                RetroPaint.Label(ctx, i.ToString(), p.X, p.Y + 1.8, 5);
            }
        }
        if (ends is not { Length: 2 }) return;
        // The words sit under the end stops, growing away from the knob.
        var low = RetroPaint.Polar(-135, r + 9);
        RetroPaint.Label(ctx, ends[0], low.X + 2, low.Y + 5.2, 4.2, anchor: 1);
        RetroPaint.Label(ctx, ends[1], -low.X - 2, low.Y + 5.2, 4.2, anchor: -1);
    }

    private void RenderPositions(DrawingContext ctx, double r)
    {
        var names = PositionNames;
        for (int i = 0; i < names.Length; i++)
        {
            double a = StartAngle + StepAngle * i;
            var tick = RetroPaint.Polar(a, r + 3.6);
            ctx.DrawEllipse(RetroPaint.LabelBrush, null, tick, 0.55, 0.55);
            var p = RetroPaint.Polar(a, r + 10);
            // Names to the side of the knob start or end at the mark, so a
            // long one grows away from the knob, not over it.
            double side = Math.Sin(a * Math.PI / 180);
            int anchor = side > 0.5 ? -1 : side < -0.5 ? 1 : 0;
            double x = anchor == 0 ? p.X : RetroPaint.Polar(a, r + 6).X;
            RetroPaint.Label(ctx, names[i], x, p.Y + 1.8, 5, anchor: anchor);
        }
    }

    // The main tuning knob. r is the grip's outer edge (81 on the panel).
    private void RenderDial(DrawingContext ctx, double r)
    {
        double u = r / 81;   // the mockup's knob is 81 units
        ctx.DrawEllipse(DialWell, null, default, r + 3 * u, r + 3 * u);
        ctx.DrawEllipse(DialGrip, ShowFocus ? FocusPen : Rim, default, r, r);
        // Ribs across the rubber grip.
        const int ribs = 132;
        for (int i = 0; i < ribs; i++)
        {
            double a = 360.0 * i / ribs + _encoderAngle;
            ctx.DrawLine(DialKnurl, RetroPaint.Polar(a, 72.5 * u), RetroPaint.Polar(a, 79.5 * u));
        }
        ctx.DrawEllipse(DialGap, null, default, 63 * u, 63 * u);
        ctx.DrawEllipse(DialFace, DialFaceRim, default, 60.5 * u, 60.5 * u);
        // Turned-metal rings on the face. They are round, so they need not turn.
        for (int i = 0; i < 70; i++)
        {
            double rr = (2 + i * 0.84) * u;
            ctx.DrawEllipse(null, i % 2 == 1 ? SpinLight : SpinDark, default, rr, rr);
        }
        using (ctx.PushTransform(Matrix.CreateRotation(_encoderAngle * Math.PI / 180)))
            ctx.DrawEllipse(Dimple, DimpleRim, new Point(0, -40 * u), 10.5 * u, 10.5 * u);
    }

    /// <summary>Turns the knob by whole clicks, as the wheel, a drag and the arrow keys do.</summary>
    public void Turn(int clicks)
    {
        if (clicks == 0 || !IsEffectivelyEnabled) return;
        // No tooltip over a knob that is being turned: it comes back once the
        // pointer has left the knob.
        if (IsPointerOver && ToolTip.GetServiceEnabled(this))
        {
            ToolTip.SetServiceEnabled(this, false);
            _tipOff = true;
        }
        switch (Kind)
        {
            case RetroKnobKind.Pot:
                double v = Math.Clamp(Value + clicks * StepSize, Minimum, Maximum);
                if (v == Value) return;          // against the end stop
                SetCurrentValue(ValueProperty, v);
                break;
            case RetroKnobKind.Switch:
                int i = Math.Clamp(SelectedIndex + clicks, 0, Math.Max(0, PositionNames.Length - 1));
                if (i == SelectedIndex) return;
                SetCurrentValue(SelectedIndexProperty, i);
                break;
            default:
                _encoderAngle = (_encoderAngle + clicks * (IsDial ? 6 : 12)) % 360;
                InvalidateVisual();
                break;
        }
        Turned?.Invoke(this, clicks);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        e.Handled = true;    // never scroll or tune whatever is behind the panel
        Turn(SliderWheel.Clicks(this, e));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _drag = true;
        _dragAcc = 0;
        // Screen distance, not panel units: the feel stays the same however
        // far the panel is stretched.
        _lastY = e.GetPosition(null).Y;
        e.Pointer.Capture(this);
        _focusByPointer = true;
        Focus(NavigationMethod.Pointer);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_drag) return;
        double y = e.GetPosition(null).Y;
        _dragAcc += _lastY - y;
        _lastY = y;
        int clicks = (int)Math.Truncate(_dragAcc / DragPixelsPerClick);
        if (clicks == 0) return;
        _dragAcc -= clicks * DragPixelsPerClick;
        Turn(clicks);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _drag = false;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _drag = false;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (!_tipOff) return;
        _tipOff = false;
        ToolTip.SetServiceEnabled(this, true);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int clicks = e.Key switch { Key.Up or Key.Right => 1, Key.Down or Key.Left => -1, _ => 0 };
        if (clicks == 0) return;
        if (_focusByPointer) { _focusByPointer = false; InvalidateVisual(); }
        Turn(clicks);
        e.Handled = true;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        // Tabbing onto the knob shows the ring even after an earlier click.
        if (e.Key == Key.Tab && _focusByPointer) { _focusByPointer = false; InvalidateVisual(); }
    }
}
