using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SimpleHPSDR.Controls.Retro;

public enum RetroAnchor { Start, Middle, End }

/// <summary>
/// Loose lettering on the retro panel. Placed on the panel's canvas the way
/// the mockup places SVG text: Canvas.Left is the anchor point (the start,
/// middle or end of the text, as <see cref="Anchor"/> says) and Canvas.Top is
/// the baseline. The control has no size of its own and takes no input.
/// </summary>
public sealed class RetroLabel : Control
{
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<RetroLabel, string?>(nameof(Text));
    public static readonly StyledProperty<double> TextSizeProperty =
        AvaloniaProperty.Register<RetroLabel, double>(nameof(TextSize), 5.6);
    public static readonly StyledProperty<RetroAnchor> AnchorProperty =
        AvaloniaProperty.Register<RetroLabel, RetroAnchor>(nameof(Anchor), RetroAnchor.Middle);
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        AvaloniaProperty.Register<RetroLabel, IBrush?>(nameof(Foreground));
    public static readonly StyledProperty<bool> ItalicProperty =
        AvaloniaProperty.Register<RetroLabel, bool>(nameof(Italic));
    public static readonly StyledProperty<double> LetterSpacingProperty =
        AvaloniaProperty.Register<RetroLabel, double>(nameof(LetterSpacing));

    public string? Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    /// <summary>Text size in panel units (the mockup's font-size).</summary>
    public double TextSize { get => GetValue(TextSizeProperty); set => SetValue(TextSizeProperty, value); }
    public RetroAnchor Anchor { get => GetValue(AnchorProperty); set => SetValue(AnchorProperty, value); }
    /// <summary>The lettering's colour; the panel's usual light grey when not set.</summary>
    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public bool Italic { get => GetValue(ItalicProperty); set => SetValue(ItalicProperty, value); }
    /// <summary>Extra space after each character, in panel units.</summary>
    public double LetterSpacing { get => GetValue(LetterSpacingProperty); set => SetValue(LetterSpacingProperty, value); }

    static RetroLabel()
    {
        AffectsRender<RetroLabel>(TextProperty, TextSizeProperty, AnchorProperty, ForegroundProperty,
            ItalicProperty, LetterSpacingProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<RetroLabel>(false);
    }

    protected override Size MeasureOverride(Size available) => default;

    public override void Render(DrawingContext ctx)
    {
        if (string.IsNullOrEmpty(Text)) return;
        int anchor = Anchor switch { RetroAnchor.Start => -1, RetroAnchor.End => 1, _ => 0 };
        RetroPaint.Label(ctx, Text, 0, 0, TextSize, Foreground, anchor,
            Italic ? RetroPaint.ItalicFace : null, LetterSpacing);
    }
}
