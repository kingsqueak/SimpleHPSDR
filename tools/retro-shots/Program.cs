using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SimpleHPSDR.Controls.Retro;

// Renders the retro view's controls off-screen, one of each, at 1x and 3x.
// It has its own bare Application: the real one would start the engine.
var outDir = args.Length > 0 ? args[0] : "out";
Directory.CreateDirectory(outDir);
AppBuilder.Configure<ShotApp>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .WithInterFont()
    .SetupWithoutStarting();

foreach (int scale in new[] { 1, 3 })
{
    var window = new Window
    {
        Width = Sheet.W * scale, Height = Sheet.H * scale,
        Background = Brushes.Black,
        Content = new Viewbox { Stretch = Stretch.Uniform, Child = Sheet.Build() },
    };
    window.Show();
    for (int i = 0; i < 5; i++) Dispatcher.UIThread.RunJobs();
    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    Dispatcher.UIThread.RunJobs();
    if (scale == 1 && !Probe.Run(window)) return 1;
    string png = Path.Combine(outDir, $"controls-{scale}x.png");
    window.CaptureRenderedFrame()!.Save(png, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    Console.WriteLine(png);
    window.Close();
}

// The whole panel (Views/RetroMainView) at 1100 and 3300 wide, to compare
// with the mockup. Nothing in it is wired, so it needs no view model.
foreach (int width in new[] { 1100, 3300 })
{
    var window = new Window
    {
        Width = width, Height = width * 385.0 / 1100,
        Content = new SimpleHPSDR.Views.RetroMainView(),
    };
    window.Show();
    for (int i = 0; i < 5; i++) Dispatcher.UIThread.RunJobs();
    if (width == 1100)
    {
        // Every key and knob on the panel names its function in a tooltip.
        var bare = window.GetVisualDescendants()
            .Where(v => v is RetroKnob or RetroButton or RetroLamp)
            .Cast<Control>()
            .Where(c => string.IsNullOrWhiteSpace(ToolTip.GetTip(c) as string))
            .Select(c => c.Name ?? c.GetType().Name)
            .ToList();
        Console.WriteLine(bare.Count == 0 ? "ok   every key, knob and lamp on the panel has a tooltip"
            : "FAIL no tooltip on: " + string.Join(", ", bare));
        if (bare.Count > 0) Environment.ExitCode = 1;
    }
    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    Dispatcher.UIThread.RunJobs();
    string png = Path.Combine(outDir, $"panel-{width}.png");
    window.CaptureRenderedFrame()!.Save(png, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    Console.WriteLine(png);
    window.Close();
}
return 0;

sealed class ShotApp : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());
}

static class Sheet
{
    public const double W = 760, H = 330;
    public static RetroKnob Pot = null!, Encoder = null!, Ring = null!, Inner = null!, Switch = null!;
    public static RetroButton Key = null!;

    static T At<T>(Canvas c, T control, double x, double y, double w, double h) where T : Control
    {
        control.Width = w; control.Height = h;
        Canvas.SetLeft(control, x); Canvas.SetTop(control, y);
        c.Children.Add(control);
        return control;
    }

    // A knob by its centre and radius, as the mockup gives them.
    static RetroKnob Knob(Canvas c, double x, double y, double r, RetroKnob k) => At(c, k, x - r, y - r, 2 * r, 2 * r);

    public static Canvas Build()
    {
        var c = new Canvas
        {
            Width = W, Height = H,
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#2a2c2f"), 0), new GradientStop(Color.Parse("#17181a"), 1) },
            },
        };
        At(c, new VfdDisplay
        {
            MainHz = 28_450_000, TxHz = 28_280_000, SubHz = 28_090_000, SubOn = true, RxVfo = "A", Split = true,
            Rit = true, OffsetHz = -1250, Fine = true, FLock = true, Filter1Text = "2.7k", Filter2Text = "2.4k",
            TopMeter = VfdDisplay.SegmentsForDbm(-58), MidMeter = 0, SubMeter = VfdDisplay.SegmentsForDbm(-91),
        }, 20, 12, 720, 116);

        // Main tuning knob.
        Knob(c, 110, 232, 81, new RetroKnob { Kind = RetroKnobKind.Encoder, IsDial = true });
        // Pot with its scale; a small pot; an encoder.
        Pot = Knob(c, 250, 180, 20, new RetroKnob { Value = 7 });
        Knob(c, 250, 250, 7.5, new RetroKnob { Value = 5 });
        Encoder = Knob(c, 250, 298, 24, new RetroKnob { Kind = RetroKnobKind.Encoder });
        // Dual pot: ring and inner.
        Ring = Knob(c, 330, 180, 21, new RetroKnob { IsRing = true, Value = 1 });
        Inner = Knob(c, 330, 180, 12.6, new RetroKnob { IsInner = true, Value = 5 });
        // AGC switch ring with the key speed pot inside it.
        Knob(c, 330, 268, 20, new RetroKnob { Kind = RetroKnobKind.Switch, IsRing = true, Positions = "OFF,AUTO,FAST,MID,SLOW", StartAngle = -80, StepAngle = 40, SelectedIndex = 1 });
        Knob(c, 330, 268, 12, new RetroKnob { IsInner = true, Value = 5 });
        // ATT switch.
        Switch = Knob(c, 420, 176, 12, new RetroKnob { Kind = RetroKnobKind.Switch, Positions = "0,6,12,18 dB", StartAngle = -20, StepAngle = 35, SelectedIndex = 2 });

        // Keys.
        Key = At(c, new RetroButton { Label = "USB", HasLed = true, Lit = true }, 480, 160, 40, 15);
        At(c, new RetroButton { Label = "LSB", HasLed = true }, 524, 160, 40, 15);
        At(c, new RetroButton { Label = "MENU", LabelSize = 5.2 }, 568, 160, 38, 12);
        At(c, new RetroButton { TopLabel = "RIT", HasLed = true, Lit = true, LedColor = Color.Parse("#ffb23e") }, 620, 164, 30, 9);
        At(c, new RetroButton { TopLabel = "REC / SEND", HasLed = true, Lit = true, LedColor = Color.Parse("#ff4133") }, 660, 164, 40, 11);
        At(c, new RetroButton { Label = "5", SubLabel = "14", LabelSize = 6.4 }, 480, 196, 38, 17);
        At(c, new RetroButton { Label = "ENT" }, 524, 196, 38, 17);
        At(c, new RetroButton { Symbol = RetroButtonSymbol.Down }, 568, 196, 38, 17);
        At(c, new RetroButton { Symbol = RetroButtonSymbol.Up }, 612, 196, 38, 17);
        At(c, new RetroButton { Face = new SolidColorBrush(Color.Parse("#3a3d41")), TopLabel = "POWER", TopLabelSize = 5.6 }, 662, 198, 38, 15);
        At(c, new RetroButton { TopLabel = "VOX", HasLed = true, Lit = true }, 484, 240, 13, 17);
        At(c, new RetroButton { TopLabel = "FULL", HasLed = true }, 514, 240, 13, 17);
        At(c, new RetroButton { Label = "RX↔SUB", LabelSize = 5 }, 544, 242, 38, 13);
        At(c, new RetroButton { Label = "M▸VFO", LabelSize = 5.4 }, 588, 242, 38, 17);

        // A second display state: transmitting, entry in progress, dimmed sub off.
        At(c, new VfdDisplay
        {
            EntryText = "142", TxHz = 7_150_000, RxVfo = "B", Transmitting = true, MidMeterKind = VfdMidMeter.Swr,
            TopMeter = VfdDisplay.SegmentsForWatts(85, 150), MidMeter = VfdDisplay.SegmentsForSwr(1.4), Xit = true, MCh = true,
            Filter1Text = "500", Filter2Text = "500", MainHz = 7_150_000,
        }, 400, 270, 340, 54.8);
        return c;
    }
}

// Input checks on the 1x window, where a sheet unit is a pixel: the wheel,
// a drag, the arrow keys, the end stops, a dual knob's two halves and a key.
static class Probe
{
    static bool _ok = true;

    static void Check(string what, bool pass)
    {
        Console.WriteLine($"{(pass ? "ok  " : "FAIL")} {what}");
        _ok &= pass;
    }

    public static bool Run(Window w)
    {
        void Pump() => Dispatcher.UIThread.RunJobs();
        var none = Avalonia.Input.RawInputModifiers.None;
        var notch = new Vector(0, OperatingSystem.IsMacOS() ? 0.2 : 1.0);
        Pump();

        w.MouseWheel(new Point(250, 180), notch, none); Pump();
        Check("wheel up turns a pot one step clockwise (7 -> 7.25)", Sheet.Pot.Value == 7.25);

        w.MouseDown(new Point(250, 180), Avalonia.Input.MouseButton.Left, none);
        w.MouseMove(new Point(250, 171), none);
        w.MouseUp(new Point(250, 171), Avalonia.Input.MouseButton.Left, none); Pump();
        Check("dragging up 9 px is two steps (-> 7.75)", Sheet.Pot.Value == 7.75);

        w.KeyPressQwerty(Avalonia.Input.PhysicalKey.ArrowDown, none); Pump();
        Check("arrow down on the focused pot is one step back (-> 7.5)", Sheet.Pot.Value == 7.5);

        for (int i = 0; i < 30; i++) w.MouseWheel(new Point(250, 180), notch, none);
        Pump();
        Check("a pot stops at its maximum", Sheet.Pot.Value == 10);

        // (341, 191) is inside the inner knob's box but outside its circle.
        w.MouseWheel(new Point(341, 191), notch, none); Pump();
        Check("the ring of a dual knob turns from beside the inner knob", Sheet.Ring.Value == 1.25 && Sheet.Inner.Value == 5);
        w.MouseWheel(new Point(330, 180), -notch, none); Pump();
        Check("the inner knob turns on its own", Sheet.Ring.Value == 1.25 && Sheet.Inner.Value == 4.75);

        int turned = 0;
        Sheet.Encoder.Turned += (_, clicks) => turned += clicks;
        w.MouseWheel(new Point(250, 298), -notch, none);
        w.MouseWheel(new Point(250, 298), -notch, none); Pump();
        Check("an encoder reports its clicks (-2)", turned == -2);

        for (int i = 0; i < 5; i++) w.MouseWheel(new Point(420, 176), notch, none);
        Pump();
        Check("a switch stops at its last position", Sheet.Switch.SelectedIndex == 3);

        int pressed = 0, released = 0, clicked = 0, commands = 0;
        Sheet.Key.Pressed += (_, _) => pressed++;
        Sheet.Key.Released += (_, _) => released++;
        Sheet.Key.Click += (_, _) => clicked++;
        Sheet.Key.Command = new Relay(() => commands++);
        w.MouseDown(new Point(500, 167), Avalonia.Input.MouseButton.Left, none); Pump();
        Check("a key reports going down", pressed == 1 && released == 0);
        w.MouseUp(new Point(500, 167), Avalonia.Input.MouseButton.Left, none); Pump();
        Check("letting go over the key is a click and runs its command", released == 1 && clicked == 1 && commands == 1);
        w.MouseDown(new Point(500, 167), Avalonia.Input.MouseButton.Left, none);
        w.MouseMove(new Point(500, 240), none);
        w.MouseUp(new Point(500, 240), Avalonia.Input.MouseButton.Left, none); Pump();
        Check("letting go away from the key is a release, not a click", released == 2 && clicked == 1);
        w.KeyPressQwerty(Avalonia.Input.PhysicalKey.Space, none);
        w.KeyReleaseQwerty(Avalonia.Input.PhysicalKey.Space, none); Pump();
        Check("Space on the focused key clicks it", clicked == 2 && commands == 2);

        // Leave the sheet as it was drawn before, without the focus ring.
        Sheet.Pot.Value = 7; Sheet.Ring.Value = 1; Sheet.Inner.Value = 5; Sheet.Switch.SelectedIndex = 2;
        w.MouseDown(new Point(700, 300), Avalonia.Input.MouseButton.Left, none);
        w.MouseUp(new Point(700, 300), Avalonia.Input.MouseButton.Left, none);
        Pump();
        return _ok;
    }

    sealed class Relay(Action run) : System.Windows.Input.ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => run();
    }
}
