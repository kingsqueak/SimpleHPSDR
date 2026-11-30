using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SimpleHPSDR.Controls.Retro;

/// <summary>
/// A status lamp on the strip under the display (ON AIR, AT TUNE, AIP, SUB).
/// The control's box is the lamp (16 x 4 on the panel); <see cref="Label"/> is
/// lettered just above it, outside the box. It only shows; it takes no input.
/// </summary>
public sealed class RetroLamp : Control
{
    public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<RetroLamp, string?>(nameof(Label));
    public static readonly StyledProperty<bool> LitProperty =
        AvaloniaProperty.Register<RetroLamp, bool>(nameof(Lit));
    public static readonly StyledProperty<Color> LedColorProperty =
        AvaloniaProperty.Register<RetroLamp, Color>(nameof(LedColor), RetroPaint.LedGreen);

    public string? Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public bool Lit { get => GetValue(LitProperty); set => SetValue(LitProperty, value); }
    public Color LedColor { get => GetValue(LedColorProperty); set => SetValue(LedColorProperty, value); }

    private static readonly IBrush Off = new SolidColorBrush(Color.Parse("#1b1b1b"));

    static RetroLamp()
    {
        AffectsRender<RetroLamp>(LabelProperty, LitProperty, LedColorProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<RetroLamp>(false);
    }

    protected override Size MeasureOverride(Size available) => new(16, 4);

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w <= 0 || h <= 0) return;
        if (!string.IsNullOrEmpty(Label)) RetroPaint.Label(ctx, Label, w / 2, -3, 4.8);
        var lamp = new Rect(0, 0, w, h);
        if (Lit)
        {
            var c = LedColor;
            ctx.DrawRectangle(new SolidColorBrush(c, 0.16), null, lamp.Inflate(1.8), 2.4, 2.4);
            ctx.DrawRectangle(new SolidColorBrush(c, 0.3), null, lamp.Inflate(0.8), 1.8, 1.8);
            ctx.DrawRectangle(new SolidColorBrush(c), null, lamp, 1.2, 1.2);
        }
        else
            ctx.DrawRectangle(Off, null, lamp, 1.2, 1.2);
    }
}
