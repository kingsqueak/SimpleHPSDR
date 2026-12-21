using System.Reflection;
using SimpleHPSDR.Contracts;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.LogicalTree;
using SimpleHPSDR.ViewModels;
using SimpleHPSDR.Views;

// Never read or write the real settings: the app data folder must be under a
// throwaway home (on macOS .NET finds it via CFFIXED_USER_HOME, not HOME).
{
    var data = SimpleHPSDR.Engine.EngineHost.DataDir;
    var fake = Environment.GetEnvironmentVariable(OperatingSystem.IsMacOS() ? "CFFIXED_USER_HOME" : "HOME");
    var real = (OperatingSystem.IsMacOS() ? "/Users/" : "/home/") + Environment.UserName;
    if (string.IsNullOrEmpty(fake) || data.StartsWith(real + "/", StringComparison.Ordinal))
    {
        Console.Error.WriteLine($"Refusing to run: app data folder is {data}. Set {(OperatingSystem.IsMacOS() ? "CFFIXED_USER_HOME" : "HOME")} to a throwaway folder (see README).");
        return 1;
    }
}
var outDir = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : "out";
SimpleHPSDR.Platform.LayoutMode.ReadCommandLine(args);
Directory.CreateDirectory(outDir);
AppBuilder.Configure<SimpleHPSDR.App>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .WithInterFont()
    .SetupWithoutStarting();

var report = new StringBuilder();
const double W = 1024, H = 535;

void Pump() { for (int i = 0; i < 5; i++) Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Dispatcher.UIThread.RunJobs(); }

void Shot(Window w, string name)
{
    Pump();
    var frame = w.CaptureRenderedFrame();
    frame?.Save(Path.Combine(outDir, name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    Audit(w, name);
}

static string Label(Control c)
{
    string? s = c switch
    {
        ContentControl { Content: string t } => t,
        ContentControl cc => cc.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t)),
        _ => null,
    };
    if (string.IsNullOrEmpty(s)) s = ToolTip.GetTip(c) as string;
    if (string.IsNullOrEmpty(s)) s = c.Name;
    s = (s ?? "?").Replace("\n", " ");
    return s.Length > 40 ? s[..40] + "…" : s;
}

void Audit(Window w, string name)
{
    var client = w.ClientSize;
    report.AppendLine($"## {name}  client {client.Width}x{client.Height}");
    var root = (Control)w.Content!;
    root.Measure(Size.Infinity);
    report.AppendLine($"content natural size {root.DesiredSize.Width:0}x{root.DesiredSize.Height:0}");
    var small = new List<string>(); var off = new List<string>();
    foreach (var c in w.GetVisualDescendants().OfType<Control>())
    {
        if (!c.IsEffectivelyVisible) continue;
        bool hit = c is Button or ToggleButton or CheckBox or ComboBox or Slider or TextBox or NumericUpDown or MenuItem or TabItem or RadioButton
                   || c.GetType().Namespace == "SimpleHPSDR.Controls";
        if (!hit) continue;
        if (c.Parent is Control p && (p is Button or ComboBox or NumericUpDown or Slider)) continue;
        var tb = c.GetTransformedBounds();
        if (tb is null) continue;
        var r = tb.Value.Bounds.TransformToAABB(tb.Value.Transform);
        var clip = tb.Value.Clip;
        string lbl = $"{c.GetType().Name} '{Label(c)}' {r.Width:0}x{r.Height:0} at {r.X:0},{r.Y:0}";
        if (r.Width < 1 || r.Height < 1) continue;
        bool clipped = clip.Width < r.Width - 1 || clip.Height < r.Height - 1 || r.Right > client.Width + 1 || r.Bottom > client.Height + 1;
        if (clipped) off.Add(lbl + $" (visible {clip.Width:0}x{clip.Height:0})");
        double min = c is Slider ? r.Height : Math.Min(r.Width, r.Height);
        if (c is Slider) { if (r.Height < 32) small.Add(lbl); }
        else if (min < 40) small.Add(lbl);
    }
    report.AppendLine($"### clipped or off-window ({off.Count})");
    foreach (var s in off) report.AppendLine("- " + s);
    report.AppendLine($"### under 40 px ({small.Count})");
    foreach (var s in small) report.AppendLine("- " + s);
    report.AppendLine();
}

Window Make(Window w, double width, double height)
{
    w.MinWidth = 0; w.MinHeight = 0;
    w.Width = width; w.Height = height;
    return w;
}

// --studio: only the SimpleStudio window and the TX Audio page.
if (args.Contains("--studio"))
{
    StudioShots();
    File.WriteAllText(Path.Combine(outDir, "audit.md"), report.ToString());
    Console.WriteLine("done");
    return 0;
}

// ---- Main window ----
var vm = new MainViewModel();
void SetProp(object o, string p, object v)
{
    var pi = o.GetType().GetProperty(p, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
    if (pi?.SetMethod != null) pi.SetValue(o, v);
    else
    {
        var f = o.GetType().GetField("_" + char.ToLower(p[0]) + p[1..], BindingFlags.NonPublic | BindingFlags.Instance);
        if (f != null) f.SetValue(o, v); else Console.WriteLine($"no setter {p}");
    }
}
SetProp(vm, "IsConnected", true);
SetProp(vm, "RadioLabel", "ANAN-G2 Ultra · 192.168.16.2");
SetProp(vm, "Status", "Connected · RX");
SetProp(vm, "AntennaBoxesEnabled", true);
SetProp(vm, "VfoHz", 14_225_000L);
foreach (var (slot, lbl, lo, hi) in new[] { ("F1", "5.0k", 63, 5000), ("F2", "4.0k", 100, 4000), ("F3", "3.5k", 100, 3500), ("F4", "3.0k", 100, 3000), ("F5", "2.8k", 100, 2800) })
    vm.Filters.Add(new FilterSlot(SimpleHPSDR.Contracts.RxMode.USB, new SimpleHPSDR.Engine.FilterPreset(slot, lbl, lo, hi), _ => Task.CompletedTask, _ => Task.CompletedTask, _ => Task.CompletedTask) { IsSelected = slot == "F2" });
// --usb: a USB receiver (SDRplay RSPdx) connected: no transmitter, its own front end in place of ATT.
if (args.Contains("--usb"))
{
    SetProp(vm, "RadioLabel", "RSPdx 2001068442");
    SetProp(vm, "CanTransmit", false);
    SetProp(vm, "IsUsbRadio", true);
    SetProp(vm, "UsbAntennaChoices", new[] { "Antenna A", "Antenna B", "Antenna C" });
    SetProp(vm, "UsbAntenna", "Antenna C");
    SetProp(vm, "ShowUsbAntenna", true);
    SetProp(vm, "UsbLnaMax", 19.0);
    SetProp(vm, "UsbAutoLna", true);
    SetProp(vm, "UsbLnaStep", 2.0);
    SetProp(vm, "UsbLnaText", "step 5 (auto, from 2)");
    SetProp(vm, "UsbHasIfGain", true);
    SetProp(vm, "UsbIfAuto", true);
    SetProp(vm, "UsbIfGain", 21.0);
    SetProp(vm, "UsbIfGainText", "21 dB (auto)");
    SetProp(vm, "UsbHasFmNotch", true);
    SetProp(vm, "UsbHasBiasT", true);
    SetProp(vm, "UsbBiasT", true);
    SetProp(vm, "UsbBiasTText", "Bias T (Antenna B)");
    SetProp(vm, "UsbBiasTTip", "Puts DC on Antenna B to power a preamp at the antenna. Only with one there: never on a socket wired to a transmitter's receive output or an antenna split, and never into a coax switch or a tuner that passes DC.");
    SetProp(vm, "UsbHasZeroIf", true);
    SetProp(vm, "UsbHasHdr", true);
    SetProp(vm, "UsbHdr", true);
    SetProp(vm, "UsbHdrWidthChoices", new[] { "Follows the span", "200 kHz", "500 kHz", "1.2 MHz", "1.7 MHz" });
    SetProp(vm, "UsbHdrWidth", "Follows the span");
    SetProp(vm, "UsbHdrText", "In use, 500 kHz wide");
    SetProp(vm, "UsbOverload", true);
    SetProp(vm, "UsbGainText", "42 dB");
    SetProp(vm, "UsbStatusText", "RSPdx 2001068442 · total gain 42 dB");
    // --vhf: the receiver's limit is known, so its VHF and UHF bands are in the Band menu; on 70 cm.
    if (args.Contains("--vhf"))
    {
        typeof(MainViewModel).GetMethod("SetReceiverMaxHz", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(vm, [2_000_000_000L]);
        typeof(MainViewModel).GetMethod("SetVfoLocal", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(vm, [446_000_000L]);
        string Typed(string t)
        {
            object?[] a = [t, 0L];
            return (bool)typeof(MainViewModel).GetMethod("TryTypedHz", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(vm, a)! ? $"{a[1]}" : "refused";
        }
        Console.WriteLine($"bands: {string.Join(" ", vm.Bands.Select(b => b.Label))}; on {vm.BandLabel}");
        foreach (var t in new[] { "14.074", "14074", "7074.5", "1010", "146.52", "162.4", "446.0", "1296.1", "2400.1", "50" })
            Console.WriteLine($"typed {t}: {Typed(t)}");
    }
    // --rtl: an RTL-SDR Blog V3 instead, on 40 m by direct sampling first (no gain control), then on the tuner.
    if (args.Contains("--rtl"))
    {
        SetProp(vm, "RadioLabel", "RTL-SDR Blog V3 00000001");
        SetProp(vm, "UsbAntennaChoices", Array.Empty<string>());
        SetProp(vm, "ShowUsbAntenna", false);
        SetProp(vm, "UsbHasIfGain", false);
        SetProp(vm, "UsbHasFmNotch", false);
        SetProp(vm, "UsbHasZeroIf", false);
        SetProp(vm, "UsbHasHdr", false);
        SetProp(vm, "UsbGainName", "Gain");
        SetProp(vm, "UsbAutoGainName", "Auto gain");
        SetProp(vm, "UsbLnaMax", 1.0);
        SetProp(vm, "UsbLnaStep", 0.0);
        SetProp(vm, "UsbLnaText", "none (direct sampling)");
        SetProp(vm, "UsbFrontEndNote", "HF by direct sampling (Q branch): no gain control.");
        SetProp(vm, "UsbBiasTText", "Bias T");
        SetProp(vm, "UsbBiasTTip", "Puts DC on its antenna socket to power a preamp at the antenna. Only with one there: never on a socket wired to a transmitter's receive output or an antenna split, and never into a coax switch or a tuner that passes DC.");
        SetProp(vm, "UsbGainText", "0 dB");
        SetProp(vm, "UsbStatusText", "RTL-SDR Blog V3 00000001 · total gain 0 dB");
        SetProp(vm, "UsbOverload", false);
        if (args.Contains("--rtl-tuner"))
        {
            SetProp(vm, "UsbLnaMax", 28.0);
            SetProp(vm, "UsbLnaStep", 0.0);
            SetProp(vm, "UsbLnaText", "37.2 dB (auto, up to 49.6)");
            SetProp(vm, "UsbFrontEndNote", "R820T tuner");
            SetProp(vm, "UsbGainText", "37 dB");
            SetProp(vm, "UsbStatusText", "RTL-SDR Blog V3 00000001 · total gain 37 dB");
        }
    }
    // A rig link beside it, with the rig transmitting: the display's mark, bias T locked.
    SetProp(vm, "UsbBiasT", false);
    SetProp(vm, "RigLinkActive", true);
    SetProp(vm, "RigTransmitting", true);
    SetProp(vm, "RigLinkText", "Rig: transmitting");
    // --rig-key: "Key the rig" is on, so MOX shows (alone: TUNE and the rest stay hidden).
    if (args.Contains("--rig-key"))
    {
        SetProp(vm, "RigKeyAvailable", true);
        SetProp(vm, "RigLinkText", "Rig: transmitting (keyed from here)");
    }
}
// --diversity: a radio with two receive inputs, diversity on, so the Div button
// (desktop, touch drawer) and the retro panel's THRU/AUTO lamp show.
if (args.Contains("--diversity"))
{
    vm.HasRx2Jack = true;
    vm.Diversity.Show(new SimpleHPSDR.Contracts.DiversityConfig(true, 0.82, -137));
    vm.Diversity.ShowJackAtt(20);
    var dw = new SimpleHPSDR.Views.DiversityWindow { DataContext = vm.Diversity };
    dw.Show();
    Shot(dw, "diversity-window");
    dw.Close();
}
// --rx2: a two-input radio with the Rx2 jack as 20 m's RX antenna (A1 on the second ADC).
// There is no engine client here, so the input change itself fails into the status line.
if (args.Contains("--rx2"))
{
    var mt = typeof(MainViewModel);
    var ants = (System.Collections.Generic.Dictionary<string, SimpleHPSDR.Contracts.AntennaBandDto>)
        mt.GetField("_antennas", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(vm)!;
    ants["20m"] = new SimpleHPSDR.Contracts.AntennaBandDto("20m", "Ant1", "Ant2", "None");
    ((Task)mt.GetMethod("LoadAntennasAsync", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(vm, null)!).Wait(2000);
    Dispatcher.UIThread.RunJobs();
    vm.HasRx2Jack = true;
    Console.WriteLine($"rx2: before  Ant='{vm.AntennaText}' RX='{vm.RxAntLabel}' choices={string.Join(",", vm.RxAntennas.Select(c => c.Label))} attOnJack={vm.AttOnRx2Jack}");
    vm.RxAntennas.First(c => c.Label == "RX2").Select.Execute(null);
    Dispatcher.UIThread.RunJobs();
    Console.WriteLine($"rx2: RX2     Ant='{vm.AntennaText}' RX='{vm.RxAntLabel}' marked={string.Join(",", vm.RxAntennas.Where(c => c.IsSelected).Select(c => c.Label))} relay={string.Join(",", vm.RxRelayAntennas.Where(c => c.IsSelected).Select(c => c.Label))} attOnJack={vm.AttOnRx2Jack} bands={string.Join(",", vm.AppSettings.RxOnRx2JackBands)}");
}
void Notify(object o, string n) => o.GetType().GetMethod("OnPropertyChanged", BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string)])!.Invoke(o, [n]);
vm.SidePanel = args.Contains("--side");
var main = new MainWindow { DataContext = vm };
SimpleHPSDR.Platform.LayoutMode.Watch(main, vm.AppSettings);
SimpleHPSDR.Platform.TouchWindows.Enable();
typeof(MainWindow).GetField("_started", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(main, true);
var mainPrefix = SimpleHPSDR.Platform.LayoutMode.Override switch
{
    "Touch" => "touch-",
    "Retro" => "retro-",
    _ => args.Contains("--side") ? "side-" : "",
};
foreach (var (w, h, n0) in new[] { (1200.0, 760.0, "main-1200x760-desktop"), (900.0, 532.0, "main-900x532"), (W, H, "main-1024x535"), (W, 600.0, "main-1024x600-fullscreen") })
{
    Make(main, w, h);
    if (!main.IsVisible) main.Show();
    Shot(main, mainPrefix + n0);
}
// --hide-tx: the transmit controls shown, then hidden as a USB receiver does
// (CanTransmit off with the view already up). Their "more" corner marks are
// adorners in the window's adorner layer and must hide with them.
if (args.Contains("--hide-tx"))
{
    int Marks() => main.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>()
        .Count(p => AdornerLayer.GetAdornedElement(p) is not null && p.IsEffectivelyVisible);
    Make(main, 1200, 760);
    Shot(main, mainPrefix + "main-1200x760-tx-shown");
    var before = Marks();
    SetProp(vm, "CanTransmit", false);
    Shot(main, mainPrefix + "main-1200x760-tx-hidden");
    var hidden = Marks();
    SetProp(vm, "CanTransmit", true);
    Pump();
    report.AppendLine($"PROBE corner marks: {before} with TX shown, {hidden} with TX hidden, {Marks()} shown again");
}
// --digital: NB1, NR2, ANF, squelch, RX Lev and the receive EQ on in USB (lit), the digital modes (dimmed,
// the engine leaves them out) and USB again.
if (args.Contains("--digital"))
{
    Make(main, 1200, 760);
    foreach (var c in vm.NoiseBlankers) c.IsSelected = Equals(c.Value, Blanker.Nb1);
    foreach (var c in vm.NoiseReductions) c.IsSelected = Equals(c.Value, NrMode.Emnr);
    SetProp(vm, "AnfOn", true);
    SetProp(vm, "SquelchOn", true);
    SetProp(vm, "RxLevelerOn", true);
    SetProp(vm, "RxEqOn", true);
    var setMode = typeof(MainViewModel).GetMethod("SetModeLocalAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;
    void Probe(string what) => report.AppendLine($"PROBE {what}: lit/bypassed NB {vm.NbLit}/{vm.NbBypassed}, NR {vm.NrLit}/{vm.NrBypassed}, "
        + $"ANF {vm.AnfLit}/{vm.AnfBypassed}, SQL {vm.SquelchLit}/{vm.SquelchBypassed}, "
        + $"RX Lev {vm.RxLevelerLit}/{vm.RxLevelerBypassed}, EQ {vm.RxEqLit}/{vm.RxEqBypassed}");
    foreach (var (mode, name) in new[] { (RxMode.USB, "usb"), (RxMode.DIGU, "digu"), (RxMode.DIGL, "digl"), (RxMode.FreeDv, "freedv"), (RxMode.USB, "usb-again") })
    {
        _ = setMode.Invoke(vm, [mode, null]);
        Shot(main, mainPrefix + "noise-" + name);
        foreach (bool adaptive in new[] { true, false })
        {
            SetProp(vm, "SquelchAdaptive", adaptive);
            Probe($"{mode}, {(adaptive ? "adaptive" : "fixed")} squelch");
        }
        SetProp(vm, "SquelchAdaptive", true);
    }
}
// --retro: the panel alone too, with its SCOPE key off (and back on after).
if (main.FindDescendantOfType<RetroMainView>() is { } retro)
{
    var scopeKey = retro.FindControl<SimpleHPSDR.Controls.Retro.RetroButton>("ScopeKey")!;
    var toggle = typeof(RetroMainView).GetMethod("ToggleScope", BindingFlags.NonPublic | BindingFlags.Instance)!;
    toggle.Invoke(retro, null);
    report.AppendLine($"PROBE retro SCOPE off: setting {vm.AppSettings.RetroSpectrum}, key lit {scopeKey.Lit}");
    foreach (var (w, h, n0) in new[] { (1200.0, 760.0, "main-1200x760-noscope"), (1400.0, 490.0, "main-1400x490-noscope") })
    {
        Make(main, w, h);
        Shot(main, mainPrefix + n0);
    }
    // The transmit meters: the key state is set on the backing fields, so
    // nothing is sent (there is no engine here anyway).
    void SetField(string name, object v) =>
        typeof(MainViewModel).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(vm, v);
    SetField("_moxOn", true);
    SetProp(vm, "FwdWatts", 62.0);
    SetProp(vm, "TxSwr", 1.6);
    SetProp(vm, "TxAlcDb", 6.0);
    SetProp(vm, "TxCompDb", 9.0);
    SetProp(vm, "CompressorOn", true);
    var display = retro.FindControl<SimpleHPSDR.Controls.Retro.VfdDisplay>("Display")!;
    var onAir = retro.FindControl<SimpleHPSDR.Controls.Retro.RetroLamp>("OnAirLamp")!;
    foreach (var meter in new[] { "Swr", "Alc", "Comp" })
    {
        vm.AppSettings.RetroMeter = meter;
        Notify(vm, "IsTransmitting");
        Make(main, 1400, 490);
        Shot(main, mainPrefix + "main-1400x490-tx-" + meter.ToLowerInvariant());
        report.AppendLine($"PROBE retro TX {meter}: transmitting {display.Transmitting}, top {display.TopMeter:0.0}, "
            + $"mid {display.MidMeterKind} {display.MidMeter:0.0}, ON AIR {onAir.Lit}");
    }
    SetField("_moxOn", false);
    SetProp(vm, "FwdWatts", 0.0);
    vm.AppSettings.RetroMeter = "Swr";
    Notify(vm, "IsTransmitting");
}
// --bench: how long resizing and button changes take, and how many layout
// passes they cause (a loop in the layout shows as passes far above the steps).
if (args.Contains("--bench"))
{
    int passes = 0;
    main.LayoutUpdated += (_, _) => passes++;
    void Bench(string what, int steps, Action<int> step)
    {
        Pump(); passes = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < steps; i++) { step(i); Pump(); main.CaptureRenderedFrame()?.Dispose(); }
        Console.WriteLine($"BENCH {what}: {sw.ElapsedMilliseconds / (double)steps:0.0} ms a step, {passes / (double)steps:0.0} layout passes a step");
    }
    Bench("idle", 100, _ => { });
    Bench("resize", 100, i => Make(main, 1000 + (i % 20) * 20, 600 + (i % 10) * 16));
    Bench("toggle ANF", 100, i => SetProp(vm, "AnfOn", i % 2 == 0));
    Bench("retune", 100, i => SetProp(vm, "VfoHz", 14_225_000L + i * 100));
    return 0;
}
// Touch layout: the drawer on each tab
if (main.GetVisualDescendants().OfType<SplitView>().FirstOrDefault() is { } drawer)
{
    Make(main, W, 600);
    drawer.IsPaneOpen = true;
    // The pane slides open: let the animation run to the end.
    for (int t = 0; t < 120; t++) { AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Dispatcher.UIThread.RunJobs(); }
    foreach (var c in drawer.GetVisualDescendants().OfType<Control>().Where(c => c.Name is { Length: > 0 } && c.Name.Contains("Pane")))
        report.AppendLine($"PROBE drawer part {c.Name} {c.GetType().Name} {c.Bounds}");
    report.AppendLine($"PROBE drawer OpenPaneLength {drawer.OpenPaneLength}");
    var dtabs = drawer.GetVisualDescendants().OfType<TabControl>().First();
    for (int i = 0; i < dtabs.ItemCount; i++)
    {
        dtabs.SelectedIndex = i;
        Shot(main, $"touch-drawer-{i}-{(dtabs.Items[i] as TabItem)?.Header}");
    }
    drawer.IsPaneOpen = false;
    for (int t = 0; t < 120; t++) { AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Dispatcher.UIThread.RunJobs(); }
}
// natural minimum: as declared
report.AppendLine($"MainWindow declared MinWidth/MinHeight: 900/560 (window manager will refuse 535)");
Make(main, W, H);
// CW mode and slice B variants
SetProp(vm, "SliceBEnabled", true); Notify(vm, "HasSliceB");
Shot(main, mainPrefix + "main-1024x535-sliceB");
SetProp(vm, "SliceBEnabled", false); Notify(vm, "HasSliceB");
SetProp(vm, "Mode", SimpleHPSDR.Contracts.RxMode.CWU); Notify(vm, "ModeIsCw"); Notify(vm, "ModeLabel");
Shot(main, mainPrefix + "main-1024x535-cw");
SetProp(vm, "Mode", SimpleHPSDR.Contracts.RxMode.USB); Notify(vm, "ModeIsCw"); Notify(vm, "ModeLabel");

// ---- Flyouts: render each flyout's content in its own window ----
int fi = 0;
foreach (var c in main.GetLogicalDescendants().OfType<Control>().ToList())
{
    foreach (var fb in new[] { (c as Button)?.Flyout, c.ContextFlyout })
    {
        if (fb is Flyout { Content: Control content } fl)
        {
            fi++;
            var host = new Window { DataContext = c.DataContext, SizeToContent = SizeToContent.WidthAndHeight };
            // Popups opened from the touch layout get its styles, as in the app.
            if (mainPrefix.Length > 0)
                host.Styles.Add(new Avalonia.Markup.Xaml.Styling.StyleInclude(new Uri("avares://SimpleHPSDR/"))
                    { Source = new Uri("avares://SimpleHPSDR/Views/TouchStyles.axaml") });
            fl.Content = null;
            host.Content = new Border { Padding = new Thickness(8), Child = content };
            host.Show();
            Pump();
            var nm = $"{mainPrefix}flyout-{fi:00}-{new string(Label(c).Where(char.IsLetterOrDigit).ToArray())}";
            Shot(host, nm);
            host.Content = null; fl.Content = content;
            host.Close();
        }
    }
}

// ---- CW, mini, guide, settings ----
var cw = Make(new CwWindow { DataContext = vm }, 520, 460); cw.Show(); Shot(cw, "cw-520x460-default");
var mini = Make(new MiniWindow { DataContext = vm }, 420, 240); mini.Show(); Shot(mini, "mini-420x240");
try
{
    var guide = new StationGuideViewModel(SimpleHPSDR.Settings.Load(), _ => { });
    var gw = Make(new StationGuideWindow { DataContext = guide }, 800, 600); gw.Show(); Shot(gw, "guide-800x600-default");
    Make(gw, W, H); Shot(gw, "guide-1024x535");
}
catch (Exception e) { Console.WriteLine("guide: " + e.Message); }

var svm = new SettingsViewModel(() => null!) { AppSettings = vm.AppSettings, HasRx2Jack = args.Contains("--rx2"),
    RxJackBandsChanged = () => typeof(MainViewModel).GetMethod("ShowAntennasForBand", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(vm, null) };
if (args.Contains("--rx2"))
{
    // Config > Antennas with Rx2 as an RX choice: 20 m is on the jack from the menu pick above.
    var st = typeof(SettingsViewModel);
    var bands = new[] { "160m", "80m", "40m", "20m", "Xvtr" }.Select(b => new AntennaBandDto(b, "Ant1", "Ant2", "None")).ToList();
    st.GetMethod("PopulateAntennas", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(svm, [new AntennaSettingsDto(true, true, bands)]);
    Task Apply() => (Task)st.GetMethod("ApplyAntennasAsync", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(svm, null)!;
    AntennaRow Row(string b) => svm.Antennas.First(r => r.Band == b);
    Console.WriteLine($"rx2: config  choices={string.Join(",", svm.RxAntennaChoices)} 20m={Row("20m").RxChoice} 40m={Row("40m").RxChoice}");
    Row("40m").RxChoice = "Rx2";
    Apply().Wait(2000);
    Console.WriteLine($"rx2: 40m on  40m={Row("40m").RxChoice} relay={Row("40m").RxAnt} bands={string.Join(",", vm.AppSettings.RxOnRx2JackBands)}");
    Row("20m").RxChoice = "Ant2";
    Apply().Wait(2000);
    Dispatcher.UIThread.RunJobs();
    Console.WriteLine($"rx2: 20m off 20m={Row("20m").RxChoice} bands={string.Join(",", vm.AppSettings.RxOnRx2JackBands)} mainRX='{vm.RxAntLabel}'");
}
if (args.Contains("--usb"))
{
    // Config > Rig with a TS-590SG connected and transmitting.
    svm.RigLoaded = true;
    foreach (var p in new[] { "/dev/cu.Bluetooth-Incoming-Port", "/dev/cu.usbserial-AB0KQ3XZ", "/dev/cu.SLAB_USBtoUART" })
        svm.RigPorts.Add(p);
    svm.RigEnabled = true;
    svm.RigPort = "/dev/cu.usbserial-AB0KQ3XZ";
    svm.RigStateKind = "ok";
    svm.RigStateText = "Connected · the rig is transmitting (receiver muted)";
    svm.RigTransmittingNow = true;
    svm.RigDetailText = "TS-590SG · 14.074000 MHz · USB-DATA";
    if (args.Contains("--rig-key"))
    {
        svm.RigKeyRig = true;
        svm.RigStateText = "Connected · the rig is keyed from here";
    }
}
var sw = Make(new SettingsWindow { DataContext = svm }, 1040, 720);
sw.Show();
Shot(sw, "settings-1040x720-default");
Make(sw, W, H);
var tabs = sw.GetVisualDescendants().OfType<TabControl>().First();
for (int i = 0; i < tabs.ItemCount; i++)
{
    tabs.SelectedIndex = i;
    var hdr = (tabs.Items[i] as TabItem)?.Header?.ToString() ?? i.ToString();
    Shot(sw, $"settings-1024x535-tab{i:00}-{new string(hdr.Where(char.IsLetterOrDigit).ToArray())}");
}

// Config > Rig whole, as it looks once loaded.
if (args.Contains("--usb"))
{
    svm.Loading = false;
    tabs.SelectedIndex = Enumerable.Range(0, tabs.ItemCount).First(i => (tabs.Items[i] as TabItem)?.Header?.ToString() == "Rig");
    Make(sw, 1040, 900);
    Shot(sw, "settings-rig-1040x900");
    // The same page linked through 590Ctrl's TCI server.
    svm.RigKindIndex = 1;
    svm.RigHost = "127.0.0.1";
    svm.RigTciPort = 40002;
    svm.RigTransmittingNow = false;
    svm.RigStateText = "Connected";
    svm.RigDetailText = "TS-590SG · 7.074000 MHz · USB-DATA";
    Shot(sw, "settings-rig-tci-1040x900");
    // Hamlib: rigctld started here for an IC-7300.
    foreach (var m in new[] { "Icom IC-7300 (3073)", "Icom IC-7300MK2 (3094)", "Kenwood TS-590SG (2037)", "Yaesu FTDX-10 (1042)" })
        svm.RigHamlibModelNames.Add(m);
    svm.RigKindIndex = 2;
    svm.RigHamlibModelText = "Icom IC-7300 (3073)";
    svm.RigBaud = 19200;
    svm.RigPort = "/dev/cu.SLAB_USBtoUART";
    svm.RigHamlibText = "Hamlib 4.7.2 2026-06-21T13:07:37Z SHA=40f63488f 64-bit · /opt/homebrew/bin/rigctld · 313 rig models";
    svm.RigStateText = "Connected";
    svm.RigDetailText = "Icom IC-7300 · 14.074000 MHz · USB-DATA";
    Make(sw, 1040, 901); Pump(); Make(sw, 1040, 900); Shot(sw, "settings-rig-hamlib-1040x900");
    // Hamlib not installed.
    svm.RigHamlibMissing = true;
    svm.RigHamlibText = "rigctld was not found. Install Hamlib (Homebrew: brew install hamlib), or give rigctld's path on the Rig page.";
    svm.RigStateKind = "warn";
    svm.RigStateText = "Can't use rigctld";
    svm.RigDetailText = "rigctld on /dev/cu.SLAB_USBtoUART: rigctld was not found.";
    Make(sw, 1040, 901); Pump(); Make(sw, 1040, 900); Shot(sw, "settings-rig-hamlib-missing-1040x900");
    // flrig.
    svm.RigKindIndex = 4;
    svm.RigStateKind = "ok";
    svm.RigStateText = "Connected";
    svm.RigDetailText = "FTDX-10 · 7.074000 MHz · USB-DATA";
    Make(sw, 1040, 901); Pump(); Make(sw, 1040, 900); Shot(sw, "settings-rig-flrig-1040x900");
}
// --rtl: the radio picker with RTL receivers listed, an rtl_tcp server chosen (Forget shown),
// then the address box set for an rtl_tcp server.
if (args.Contains("--rtl"))
{
    var pvm = new RadioPickerViewModel(new SimpleHPSDR.Engine.StationClient(new Uri("http://127.0.0.1:9")), autoConnect: false);
    RadioInfo Usb(string family, string model, string serial) => new("", "usb:" + serial, model, "", false,
        new Dictionary<string, string> { ["protocol"] = "USB", ["family"] = family, ["model"] = model, ["serial"] = serial, ["receiveOnly"] = "true" });
    pvm.Radios.Add(new RadioEntry(new RadioInfo("00:1c:c0:a2:13:dd", "192.168.16.2", "OrionMkII", "2.2", false,
        new Dictionary<string, string> { ["protocol"] = "P2", ["numReceivers"] = "4" })));
    pvm.Radios.Add(new RadioEntry(Usb("SDRplay", "RSPdx", "2001068442")));
    pvm.Radios.Add(new RadioEntry(Usb("RTL-SDR", "RTL-SDR Blog V4", "00000001")));
    var tcp = new RadioEntry(Usb("rtl_tcp", "rtl_tcp server", "pi.local:1234"));
    pvm.Radios.Add(tcp);
    pvm.Selected = tcp;
    pvm.Status = "Found 4 radios.";
    pvm.RspDrivers = ["SDRplay API", "simplersp"];
    pvm.RspDriver = "simplersp";
    var pick = Make(new RadioPickerWindow { DataContext = pvm }, 520, 560);
    pick.Show();
    Shot(pick, "picker-rtl-tcp-selected");
    pvm.Selected = null;
    pvm.ManualRtlTcp = true;
    Shot(pick, "picker-rtl-tcp-typed");
    pick.Close();
    svm.Loading = true;
    Make(sw, W, H);
}

// The mic expander section, both types, with every other section as it opens.
svm.HasDexp = true;
svm.HasSimpleExpander = true;
svm.HasMonIdleSilence = true;
svm.TxAudioPageShown = true;
svm.ExpanderMeterDb = -32;
svm.ExpanderMeterText = "-32 dB, reduced by 0 dB";
tabs.SelectedIndex = Enumerable.Range(0, tabs.ItemCount).First(i => (tabs.Items[i] as TabItem)?.Header?.ToString() == "TX Audio");
Make(sw, 1040, 1500);
Shot(sw, "settings-txaudio-expander-simple");
svm.ExpanderTypeIndex = SettingsViewModel.ExpanderTypeGate;
Shot(sw, "settings-txaudio-expander-gate");

StudioShots();

// ---- Does Holding raise ContextRequested (long-press opens context menus)? ----
var probe = new Button { Content = "probe" };
bool ctx = false; probe.ContextRequested += (_, _) => ctx = true;
var pw = new Window { Content = probe, Width = 200, Height = 100 }; pw.Show(); Pump();
var hctor = typeof(HoldingRoutedEventArgs).GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).OrderByDescending(k => k.GetParameters().Length).First();
report.AppendLine("PROBE Holding ctor: " + string.Join(", ", hctor.GetParameters().Select(q => q.ParameterType.Name)));
var hargs = hctor.GetParameters().Select(q => q.ParameterType == typeof(HoldingState) ? (object)HoldingState.Started : q.ParameterType == typeof(Point) ? new Point(10, 10) : q.ParameterType == typeof(PointerType) ? PointerType.Touch : null).ToArray();
var hev = (HoldingRoutedEventArgs)hctor.Invoke(hargs);
try { probe.RaiseEvent(hev); } catch (Exception ex) { report.AppendLine("PROBE raise failed: " + ex.Message); }
report.AppendLine($"PROBE Holding(Started, Touch) -> ContextRequested raised: {ctx}");
ctx = false;
var r2 = typeof(InputElement).Assembly.GetType("Avalonia.Input.HoldingRoutedEventArgs");
report.AppendLine($"PROBE IsHoldingEnabled default: {InputElement.GetIsHoldingEnabled(probe)}, IsHoldWithMouseEnabled default: {InputElement.GetIsHoldWithMouseEnabled(probe)}");
var pinch = typeof(InputElement).Assembly.GetTypes().FirstOrDefault(t => t.Name == "PinchGestureRecognizer");
report.AppendLine($"PROBE PinchGestureRecognizer: {pinch?.FullName} public={pinch?.IsPublic}");
foreach (var t in typeof(InputElement).Assembly.GetTypes().Where(t => t.IsPublic && t.Name.EndsWith("GestureRecognizer")))
    report.AppendLine($"PROBE recognizer: {t.FullName}");

// ---- Long press = right-click (mouse: buttons only) ----
{
    SimpleHPSDR.Controls.LongPress.Enable();
    void Hold(Window w, Point at, int ms)
    {
        w.MouseDown(at, MouseButton.Left);
        var until = DateTime.UtcNow.AddMilliseconds(ms);
        while (DateTime.UtcNow < until) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(20); }
        w.MouseUp(at, MouseButton.Left);
        Pump();
    }
    int clicks = 0;
    var flyout = new Flyout { Content = new TextBlock { Text = "menu" } };
    var hb = new Button { Content = "hold me", Width = 120, Height = 48, ContextFlyout = flyout };
    hb.Click += (_, _) => clicks++;
    var hw = new Window { Content = hb, Width = 300, Height = 200 }; hw.Show(); Pump();
    Hold(hw, new Point(60, 100), 100);
    report.AppendLine($"PROBE menu button, short press: clicks {clicks}, menu {flyout.IsOpen}");
    clicks = 0; Hold(hw, new Point(60, 100), 1200);
    report.AppendLine($"PROBE menu button, long press: clicks {clicks}, menu {flyout.IsOpen}");
    flyout.Hide(); hw.Close();

    int plain = 0;
    var pb = new Button { Content = "MOX-like", Width = 120, Height = 48 };
    pb.Click += (_, _) => plain++;
    var plw = new Window { Content = pb, Width = 300, Height = 200 }; plw.Show(); Pump();
    Hold(plw, new Point(60, 100), 1200);
    report.AppendLine($"PROBE plain button, slow click: clicks {plain}");
    plw.Close();

    var sv = new SimpleHPSDR.Controls.SpectrumView();
    int tunes = 0, menus = 0;
    sv.TuneRequested += _ => tunes++;
    sv.MenuRequested += _ => menus++;
    var sw2 = new Window { Content = sv, Width = 600, Height = 300 }; sw2.Show(); Pump();
    Hold(sw2, new Point(300, 80), 1200);
    report.AppendLine($"PROBE spectrum, mouse held still: tunes {tunes}, slice menus {menus}");

    var tb = new TextBox { Text = "select me", Width = 200 };
    var tw = new Window { Content = tb, Width = 300, Height = 200 }; tw.Show(); Pump();
    Hold(tw, new Point(150, 100), 1200);
    report.AppendLine($"PROBE text box, mouse held: context menu {tb.ContextFlyout?.IsOpen == true || (tb.ContextMenu?.IsOpen ?? false)}");
    tw.Close(); sw2.Close();
}

// ---- Flick to glide on the spectrum ----
{
    var fv = new SimpleHPSDR.Controls.SpectrumView { Fling = true };
    typeof(SimpleHPSDR.Controls.SpectrumView).GetField("_hzPerPixel", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(fv, 1.0);
    typeof(SimpleHPSDR.Controls.SpectrumView).GetField("_wfWidth", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(fv, 800);
    var pans = new List<(DateTime T, long Hz)>(); int ended = 0;
    fv.PanRequested += hz => pans.Add((DateTime.UtcNow, hz));
    fv.PanEnded += () => ended++;
    var fw2 = new Window { Content = fv, Width = 800, Height = 300 }; fw2.Show(); Pump();
    void Drag(double from, double to, int stepMs, int pauseMs)
    {
        pans.Clear(); ended = 0;
        fw2.MouseDown(new Point(from, 100), MouseButton.Left);
        for (int i = 1; i <= 10; i++)
        {
            fw2.MouseMove(new Point(from + (to - from) * i / 10, 100));
            Dispatcher.UIThread.RunJobs(); Thread.Sleep(stepMs);
        }
        Thread.Sleep(pauseMs);
        fw2.MouseUp(new Point(to, 100), MouseButton.Left);
        int atRelease = pans.Count;
        // The headless dispatcher doesn't deliver this timer's ticks, so step
        // the glide by hand at its own 16 ms pace while its timer is on.
        var step = typeof(SimpleHPSDR.Controls.SpectrumView).GetMethod("FlingStep", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var timerField = typeof(SimpleHPSDR.Controls.SpectrumView).GetField("_flingTimer", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var until = DateTime.UtcNow.AddSeconds(3);
        while (DateTime.UtcNow < until && timerField.GetValue(fv) is DispatcherTimer { IsEnabled: true })
        {
            Thread.Sleep(16);
            step.Invoke(fv, null);
        }
        report.AppendLine($"PROBE fling {from}->{to} in {10 * stepMs} ms, pause {pauseMs} ms: pans during drag {atRelease}, after release {pans.Count - atRelease}, last Hz {(pans.Count > 0 ? pans[^1].Hz : 0)}, glide ms {(pans.Count > atRelease ? (pans[^1].T - pans[atRelease].T).TotalMilliseconds : 0):0}, PanEnded {ended}");
    }
    Drag(500, 300, 8, 0);     // quick flick
    Drag(500, 300, 40, 0);    // slow drag
    Drag(500, 300, 8, 200);   // quick, then held still before release
    fw2.Close();
}

// ---- Manual notches on the spectrum: hover lights one, wheel sizes it, drag moves it ----
{
    var nv = new SimpleHPSDR.Controls.SpectrumView();
    var svType = typeof(SimpleHPSDR.Controls.SpectrumView);
    svType.GetField("_hzPerPixel", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(nv, 10.0);
    svType.GetField("_wfWidth", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(nv, 800);
    svType.GetField("_centerHz", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(nv, 14_074_000L);
    nv.Notches = [new(14_074_000, 100, true), new(14_076_000, 400, true)];   // x 400 (10 px), x 600 (40 px)
    int tunes = 0, pans = 0, ended = 0;
    var widths = new List<(int I, int Steps)>();
    var moves = new List<(int I, long Hz)>();
    nv.TuneRequested += _ => tunes++;
    nv.PanRequested += _ => pans++;
    nv.NotchWidthStepped += (i, s) => widths.Add((i, s));
    nv.NotchMoved += (i, hz) => moves.Add((i, hz));
    nv.NotchMoveEnded += _ => ended++;
    var nw = new Window { Content = nv, Width = 800, Height = 300 }; nw.Show(); Pump();
    nw.MouseMove(new Point(403, 60));
    Shot(nw, "spectrum-notch-hover");
    double click = OperatingSystem.IsMacOS() ? 0.2 : 1.0;   // one wheel notch (SliderWheel.ClickDelta)
    nw.MouseWheel(new Point(403, 60), new Vector(0, click));
    nw.MouseWheel(new Point(590, 60), new Vector(0, -click));
    nw.MouseWheel(new Point(200, 60), new Vector(0, click));   // off the notches: tunes, not sized
    report.AppendLine($"PROBE notch wheel: {string.Join(", ", widths.Select(w => $"notch {w.I} {w.Steps:+0;-0}"))}");
    nw.MouseDown(new Point(403, 60), MouseButton.Left);
    for (int i = 1; i <= 10; i++) { nw.MouseMove(new Point(403 + 5 * i, 60)); Dispatcher.UIThread.RunJobs(); }
    Shot(nw, "spectrum-notch-drag");
    nw.MouseUp(new Point(453, 60), MouseButton.Left);
    report.AppendLine($"PROBE notch drag: moves {moves.Count}, last {(moves.Count > 0 ? $"notch {moves[^1].I} at {moves[^1].Hz}" : "none")} (want notch 0 at 14074500), ended {ended}, tunes {tunes}, pans {pans}");
    moves.Clear(); ended = 0;
    nw.MouseDown(new Point(400, 60), MouseButton.Left); nw.MouseUp(new Point(400, 60), MouseButton.Left);
    nw.MouseDown(new Point(200, 60), MouseButton.Left);
    for (int i = 1; i <= 10; i++) { nw.MouseMove(new Point(200 + 5 * i, 60)); Dispatcher.UIThread.RunJobs(); }
    nw.MouseUp(new Point(250, 60), MouseButton.Left);
    report.AppendLine($"PROBE notch click then drag off notches: tunes {tunes} (want 1), notch moves {moves.Count} (want 0), pans {pans} (want >0)");
    nw.Close();
}

// ---- The close-up's pointer line and frequency flag ----
{
    var fs = new SimpleHPSDR.Controls.FilterScope();
    var scopeType = typeof(SimpleHPSDR.Controls.FilterScope);
    scopeType.GetField("_low", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(fs, 100);
    scopeType.GetField("_high", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(fs, 2800);
    var scopeWin = new Window { Content = fs, Width = 420, Height = 84 }; scopeWin.Show(); Pump();
    foreach (var (x, y, n) in new[] { (105.0, 50.0, "mid"), (400.0, 10.0, "right-edge"), (2.0, 80.0, "left-bottom") })
    {
        scopeWin.MouseMove(new Point(x, y));
        Shot(scopeWin, "closeup-hover-" + n);
    }
    bool shown = scopeType.GetField("_hover", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(fs) is not null;
    scopeWin.MouseMove(new Point(210, 200));   // out of the window
    Pump();
    report.AppendLine($"PROBE close-up hover: shown inside {shown}, shown after leaving {scopeType.GetField("_hover", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(fs) is not null}");
    scopeWin.Close();
}

// ---- A height-limited flyout presenter scrolls (what ScreenFit relies on) ----
var tall = new StackPanel { Children = { new Border { Height = 900, Width = 300 } } };
var fp = new FlyoutPresenter { Content = tall, MaxHeight = 519 };
var fw = new Window { Content = fp, Width = 400, Height = 600 }; fw.Show(); Pump();
report.AppendLine($"PROBE FlyoutPresenter MaxHeight 519 with 900 content: height {fp.Bounds.Height:0}, ScrollViewer in template: {fp.GetVisualDescendants().OfType<ScrollViewer>().Any()}");
var mfp = new MenuFlyoutPresenter { MaxHeight = 300 };
for (int i = 0; i < 30; i++) mfp.Items.Add(new MenuItem { Header = $"Item {i}" });
var mw = new Window { Content = mfp, Width = 300, Height = 600 }; mw.Show(); Pump();
report.AppendLine($"PROBE MenuFlyoutPresenter MaxHeight 300 with 30 items: height {mfp.Bounds.Height:0}, ScrollViewer: {mfp.GetVisualDescendants().OfType<ScrollViewer>().Any()}");
// ---- Layout decision ----
report.AppendLine($"PROBE layout status: {svm.LayoutStatus}");
svm.LayoutIndex = 2;
report.AppendLine($"PROBE after choosing Touch: current {SimpleHPSDR.Platform.LayoutMode.Current}; {svm.LayoutStatus}");
svm.LayoutIndex = 3;
report.AppendLine($"PROBE after choosing Retro: current {SimpleHPSDR.Platform.LayoutMode.Current}; {svm.LayoutStatus}");
svm.LayoutIndex = 0;
report.AppendLine($"PROBE back to Automatic: current {SimpleHPSDR.Platform.LayoutMode.Current}; {svm.LayoutStatus}");
foreach (var w in new[] { 800.0, 1024, 1079, 1080, 1512, 1920 })
    report.AppendLine($"PROBE layout Automatic at {w}: {SimpleHPSDR.Platform.LayoutMode.Resolve("Automatic", w)}");

File.WriteAllText(Path.Combine(outDir, "audit.md"), report.ToString());
Console.WriteLine("done");
return 0;

// ---- SimpleStudio: its window with sample chains (no engine), and the TX Audio page ----
void StudioShots()
{
    var app = SimpleHPSDR.Settings.Load();
    var tx = new SettingsViewModel(() => null!) { AppSettings = app };
    tx.Studio.FetchMeters = null;
    tx.HasDexp = true;
    tx.HasSimpleExpander = true;
    tx.HasMonIdleSilence = true;
    tx.HasCfc = true;
    tx.HasSimpleStudio = true;
    tx.SimpleStudioOn = true;   // before the window exists, so nothing opens
    tx.ExpanderMeterDb = -32;
    tx.ExpanderMeterText = "-32 dB, reduced by 0 dB";
    tx.Loading = false;   // as after a load, so the page is not greyed
    var txw = Make(new SettingsWindow { DataContext = tx }, 1040, 720);
    txw.Show();
    var txTabs = txw.GetVisualDescendants().OfType<TabControl>().First();
    txTabs.SelectedIndex = Enumerable.Range(0, txTabs.ItemCount).First(i => (txTabs.Items[i] as TabItem)?.Header?.ToString() == "TX Audio");
    Pump();
    report.AppendLine($"PROBE TX Audio page shown flag: {tx.TxAudioPageShown}");
    Shot(txw, "studio-txaudio-top");
    var scroll = txw.GetVisualDescendants().OfType<ScrollViewer>().First(v => v.IsEffectivelyVisible && v.Extent.Height > 0);
    double extent = scroll.Extent.Height, view = scroll.Viewport.Height;
    report.AppendLine($"PROBE TX Audio page height {extent:0} (window shows {view:0})");
    for (int part = 1; part * (view - 60) < extent - view + 60; part++)
    {
        scroll.Offset = new Vector(0, Math.Min(part * (view - 60), extent - view));
        Shot(txw, $"studio-txaudio-part{part + 1}");
    }
    scroll.Offset = default;
    Make(txw, 1040, extent + (720 - view) + 4);
    Shot(txw, "studio-txaudio-full");
    tx.HasSimpleStudio = false;
    tx.SimpleStudioOn = false;
    Make(txw, 1040, 720);
    Shot(txw, "studio-txaudio-old-engine");
    txw.Close();

    var meter = (string id, double inPk, double inRms, double outPk, double outRms, double[] values) =>
        new SimpleHPSDR.Contracts.StudioEffectMeterDto(id, inPk, inRms, outPk, outRms, values);
    SimpleHPSDR.Contracts.StudioEffectInfo Info(string type) => SimpleHPSDR.Contracts.StudioCatalogue.Find(type)!;

    // Closing a window clears its meters, so each shot gets its readings again.
    var readings = new Dictionary<SimpleStudioViewModel, SimpleHPSDR.Contracts.SimpleStudioMetersDto>();
    void StudioShot(SimpleStudioViewModel s, string name, double width = 1120, double height = 760)
    {
        var w = Make(new SimpleStudioWindow { DataContext = s }, width, height);
        w.Show();
        if (readings.TryGetValue(s, out var r)) s.ApplyMeters(r);
        Shot(w, name);
        w.Close();
    }

    // (a) empty
    StudioShot(new SimpleStudioViewModel { Enabled = true }, "studio-a-empty");

    // (b) five effects, the compressor in full controls, with readings
    var b = new SimpleStudioViewModel { Enabled = true };
    var eq = b.Add(Info("eq"), SimpleHPSDR.StudioPresets.Find("Radio voice")!.Effects[0].Params)!;
    var ex = b.Add(Info("expander"))!;
    var comp = b.Add(Info("compressor"), new Dictionary<string, double> { ["advanced"] = 1, ["threshold"] = -24, ["ratio"] = 4 })!;
    var de = b.Add(Info("deesser"))!;
    var lim = b.Add(Info("limiter"))!;
    de.Enabled = false;
    b.Select(comp);
    readings[b] = (new SimpleHPSDR.Contracts.SimpleStudioMetersDto(true,
    [
        meter(eq.Id, -14, -24, -12, -22, []),
        meter(ex.Id, -12, -22, -12, -23, [3]),
        meter(comp.Id, -12, -23, -9, -16, [6.5, -24]),
        meter(de.Id, -9, -16, -9, -16, [0]),
        meter(lim.Id, -9, -16, -1.2, -14, [1.5]),
    ]));
    StudioShot(b, "studio-b-compressor-full");
    comp.IsOneKnob = true;
    StudioShot(b, "studio-b2-compressor-oneknob");

    // (c) the EQ selected, curve not flat
    b.Select(eq);
    StudioShot(b, "studio-c-eq");

    // (d) the multiband, with band readings
    var d = new SimpleStudioViewModel { Enabled = true };
    d.Add(Info("gate"));
    var mb = d.Add(Info("multiband"))!;
    readings[d] = (new SimpleHPSDR.Contracts.SimpleStudioMetersDto(true,
        [meter(mb.Id, -10, -20, -8, -17, [2, 5.5, 3, 0.5, 40, 52, 45, 30])]));
    StudioShot(d, "studio-d-multiband");

    // (e) a full chain of eight (wrapping), the leveler selected, no audio
    var e8 = new SimpleStudioViewModel { Enabled = true };
    foreach (var t in new[] { "gate", "eq", "deesser", "compressor", "multiband", "leveler", "reverb", "limiter" })
        e8.Add(Info(t));
    e8.Select(e8.Effects[5]);
    StudioShot(e8, "studio-e-eight-inactive");

    // (f) the same chain while the transmit slice is in DIGU: the bypass banner
    e8.BypassedInMode = "DIGU";
    StudioShot(e8, "studio-e4-bypassed-digu");
    e8.BypassedInMode = null;
    readings[e8] = (new SimpleHPSDR.Contracts.SimpleStudioMetersDto(true,
        [meter(e8.Effects[5].Id, -20, -28, -12, -19, [7.5, -24.3])]));
    StudioShot(e8, "studio-e2-eight-leveler");
    StudioShot(e8, "studio-e3-eight-at-minimum-size", 880, 640);

    // (f) dark theme (the shots above are in the light one)
    Application.Current!.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
    b.Select(comp);
    comp.IsFullControls = true;
    StudioShot(b, "studio-f-dark");
    Application.Current!.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Default;

    // Presets: each one loads
    foreach (var p in SimpleHPSDR.StudioPresets.All)
    {
        b.ApplyPreset(p);
        report.AppendLine($"PROBE preset {p.Name}: {string.Join(", ", b.Effects.Select(x => x.Type))}");
    }
    var json = System.Text.Json.JsonSerializer.Serialize(new SimpleHPSDR.Contracts.SimpleStudioSetRequest(b.ToConfig()),
        new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
    report.AppendLine($"PROBE wire: {json[..Math.Min(json.Length, 300)]}");
}
