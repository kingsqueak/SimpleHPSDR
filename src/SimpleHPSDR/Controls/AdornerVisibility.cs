using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace SimpleHPSDR.Controls;

/// <summary>
/// <c>c:AdornerVisibility.FollowAdorned="True"</c> on an adorner hides it while
/// the element it adorns is not shown. An adorner lives in the window's adorner
/// layer, not under its element, so hiding a button (or a panel around it) leaves
/// the adorner drawn where the button was: the "more" corner marks of the transmit
/// buttons stayed on screen when a USB receiver hid them. A hidden parent counts
/// too (the voice keyer row hides as a whole).
/// </summary>
public static class AdornerVisibility
{
    public static readonly AttachedProperty<bool> FollowAdornedProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("FollowAdorned", typeof(AdornerVisibility));

    public static bool GetFollowAdorned(Control c) => c.GetValue(FollowAdornedProperty);
    public static void SetFollowAdorned(Control c, bool value) => c.SetValue(FollowAdornedProperty, value);

    // The adorners on screen that follow their element. A few dozen at most;
    // IsVisible changes are rare, so each one re-checks them all.
    private static readonly HashSet<Control> Live = new();
    private static bool _updating;

    static AdornerVisibility()
    {
        FollowAdornedProperty.Changed.AddClassHandler<Control>((c, e) =>
        {
            if (e.NewValue is true)
            {
                c.AttachedToVisualTree += OnAttached;
                c.DetachedFromVisualTree += OnDetached;
                c.PropertyChanged += OnPropertyChanged;
                if (c.IsAttachedToVisualTree()) { Live.Add(c); Update(c); }
            }
            else
            {
                c.AttachedToVisualTree -= OnAttached;
                c.DetachedFromVisualTree -= OnDetached;
                c.PropertyChanged -= OnPropertyChanged;
                Live.Remove(c);
            }
        });

        Visual.IsVisibleProperty.Changed.AddClassHandler<Visual>((v, _) =>
        {
            // Our own IsVisible writes land here too: skip them.
            if (Live.Count == 0 || _updating) return;
            _updating = true;
            try { foreach (var a in Live) Update(a); }
            finally { _updating = false; }
        });
    }

    private static void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is not Control c) return;
        Live.Add(c);
        Update(c);
    }

    private static void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is Control c) Live.Remove(c);
    }

    private static void OnPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == AdornerLayer.AdornedElementProperty && sender is Control c) Update(c);
    }

    // Shown only while its element and every visual parent of it are visible.
    private static void Update(Control adorner)
    {
        if (AdornerLayer.GetAdornedElement(adorner) is not { } adorned) return;
        var shown = true;
        for (Visual? v = adorned; v is not null; v = v.GetVisualParent())
            if (!v.IsVisible) { shown = false; break; }
        if (adorner.IsVisible != shown) adorner.IsVisible = shown;
    }
}
