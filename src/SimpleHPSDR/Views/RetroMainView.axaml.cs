using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using SimpleHPSDR.Contracts;
using SimpleHPSDR.Platform;
using SimpleHPSDR.ViewModels;

namespace SimpleHPSDR.Views;

/// <summary>
/// The retro layout: a drawn front panel in the style of a TS-950SDX, on the
/// same <see cref="MainViewModel"/> as the other layouts. A skin only. Above
/// the panel, RX1's panadapter on a drawn monitor standing on the radio
/// (<see cref="Controls.Retro.RetroMonitor"/>), shown or hidden by the panel's SCOPE key (kept
/// in <see cref="Settings.RetroSpectrum"/>). The panel's controls are laid out
/// in RetroMainView.axaml; the receive side is wired in RetroMainView.Wiring.cs
/// (step 4 of the retro view plan), the transmit side in
/// RetroMainView.Transmit.cs, the tooltips in RetroMainView.Tips.cs.
/// </summary>
public partial class RetroMainView : UserControl
{
    /// <summary>With the panadapter shown, the panel takes at most this share of the height.</summary>
    private const double PanelShare = 0.6;

    /// <summary>The monitor's case is at most this share of the panel's width.</summary>
    private const double MonitorShare = 0.66;

    /// <summary>How far the monitor's foot reaches down into the panel, in panel
    /// units: past the bench and the cabinet's dark rim (4 to 7 in
    /// RetroFaceplate) to rest on the lid.</summary>
    private const double LidInset = 6.6;

    private MainViewModel? _wired;

    public RetroMainView()
    {
        InitializeComponent();

        // RX1's panadapter, as in the touch layout: a click tunes (or places a
        // notch), a slice's tag makes it active, right-click is the slice menu.
        Spectrum.TuneRequested += hz =>
        {
            if (Vm is not { } vm || vm.TryPlaceNotch(hz)) return;
            _ = vm.TuneSliceAsync(vm.TuneTargetFor(0), vm.ClickFrequency(hz));
        };
        Spectrum.PanRequested += hz => Vm?.PanTo(0, hz);
        Spectrum.PanEnded += () => Vm?.PanEnded();
        Spectrum.SliceClicked += rx => _ = Vm?.MakeActiveAsync(rx);
        Spectrum.MenuRequested += hz => MainMenus.ShowSliceMenu(Vm, hz, Spectrum, offerRx2: true);
        Spectrum.WheelTune += steps => _ = Vm?.TuneSliceByStepsAsync(Vm.TuneTargetFor(0), steps);
        // Ctrl+wheel (⌘+wheel on a Mac) zooms.
        Spectrum.ZoomRequested += dir => Vm?.ZoomStep(0, dir);
        NotchGestures.Wire(Spectrum, () => Vm);

        WirePanel();
        SetTips();
        SizeChanged += (_, _) => FitPanel();
        PanelBox.SizeChanged += (_, _) => FitMonitor();
        ShowScope();
    }

    private MainViewModel? Vm => DataContext as MainViewModel;

    // No view model, no frames: the panel alone (as in tools/retro-shots).
    private bool ScopeOn => Vm?.AppSettings.RetroSpectrum ?? false;

    // ---- the panadapter above the panel --------------------------------

    private void OnScopeKey(object? sender, EventArgs e) => ToggleScope();

    private void OnScopeItem(object? sender, RoutedEventArgs e) => ToggleScope();

    private void ToggleScope()
    {
        if (Vm is not { } vm) return;
        vm.AppSettings.RetroSpectrum = !vm.AppSettings.RetroSpectrum;
        vm.AppSettings.Save();
        ShowScope();
    }

    // Shown: the panadapter takes the height the panel leaves. Hidden: the
    // panel alone, as large as the window allows, and no frames drawn.
    private void ShowScope()
    {
        bool on = ScopeOn;
        Monitor.IsVisible = on;
        ScopeKey.Lit = on;
        Frame.RowDefinitions[0].Height = on ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        Frame.RowDefinitions[1].Height = on ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        if (_wired is { } vm) vm.FindSignalHz = on ? FindSignalHz : null;
        if (!on) Spectrum.Clear();
        FitPanel();
    }

    private void FitPanel() =>
        PanelBox.MaxHeight = ScopeOn ? Math.Max(0, Bounds.Height * PanelShare) : double.PositiveInfinity;

    // The monitor follows the panel's scale: its size in panel units, at most
    // two thirds of the panel's width, and its foot on the cabinet's lid.
    private void FitMonitor()
    {
        var box = PanelBox.Bounds.Size;
        double scale = Math.Min(box.Width / Controls.Retro.RetroFaceplate.PanelWidth,
                                box.Height / Controls.Retro.RetroFaceplate.PanelHeight);
        if (!(scale > 0)) return;
        // A Viewbox centres the panel: in the Auto row it fills the height, so
        // any spare space is beside it, never above it.
        Monitor.Unit = scale;
        Monitor.MaxFrameWidth = Controls.Retro.RetroFaceplate.PanelWidth * scale * MonitorShare;
        Monitor.Margin = new Thickness(0, 10, 0, -LidInset * scale);
    }

    private void OnPanelMenuOpening(object? sender, System.ComponentModel.CancelEventArgs e) => ScopeItem.IsChecked = ScopeOn;

    // ---- the way back to the other layouts -----------------------------

    private void OnViewDesktop(object? sender, RoutedEventArgs e) => SwitchTo(UiLayout.Desktop);

    private void OnViewTouch(object? sender, RoutedEventArgs e) => SwitchTo(UiLayout.Touch);

    // The menu closes first: this view is replaced by the other one.
    private void SwitchTo(UiLayout layout)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow window)
            Dispatcher.UIThread.Post(() => window.SwitchLayout(layout));
    }

    private void OnViewMini(object? sender, RoutedEventArgs e) =>
        (TopLevel.GetTopLevel(this) as MainWindow)?.OpenMini();

    // ---- the view model's display frames -------------------------------

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Wire();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Wire();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Unwire();
    }

    private void Wire()
    {
        var vm = VisualRoot is null ? null : Vm;
        if (ReferenceEquals(vm, _wired)) return;
        Unwire();
        if (vm is null) return;
        _wired = vm;
        vm.Display += OnDisplay;
        vm.DisplayReset += OnDisplayReset;
        vm.PropertyChanged += OnVmPropertyChanged;
        vm.Diversity.PropertyChanged += OnVmPropertyChanged;
        SetKnobRanges();
        _nbLoadedRx = -1;
        _compLoaded = false;
        WatchActivation(true);
        ShowScope();
        QueueRefresh();
    }

    private void Unwire()
    {
        if (_wired is not { } vm) return;
        _wired = null;
        WatchActivation(false);
        vm.Display -= OnDisplay;
        vm.DisplayReset -= OnDisplayReset;
        vm.PropertyChanged -= OnVmPropertyChanged;
        vm.Diversity.PropertyChanged -= OnVmPropertyChanged;
        if (vm.FindSignalHz == FindSignalHz) vm.FindSignalHz = null;
    }

    private double? FindSignalHz(int rx, long lo, long hi, double db) => Spectrum.PeakHz(lo, hi, db);

    private void OnDisplay(DisplayFrame f)
    {
        if (_wired is not { } vm || !vm.AppSettings.RetroSpectrum || f.RxId != MainViewModel.PanPrimary(0)) return;
        Spectrum.AgcLineDb = vm.AgcLineDb();
        Spectrum.Notches = vm.NotchMarks();
        Spectrum.Strip = vm.BandStrip;
        Spectrum.StripOpacity = vm.BandStripOpacity;
        SetZoomView(vm);
        Spectrum.HoldView = vm.CtunOn;
        Spectrum.TxRangeDb = vm.TxWaterfallRangeDb;
        Spectrum.Transmitting = vm.IsTransmitting;
        Spectrum.Slices = vm.PanMarks(0);
        Spectrum.PushFrame(f);
        vm.FollowNoiseFloor(Spectrum.NoiseFloorDb);
    }

    private void SetZoomView(MainViewModel vm)
    {
        Spectrum.TargetSpanHz = vm.ZoomTargetSpanFor(0);
        Spectrum.DialRx = vm.PanDialSlice(0);
    }

    private void OnDisplayReset() => Spectrum.Clear();

    // Any change: the panel shows it (Refresh, coalesced to one a dispatcher pass).
    // Zooming: redraw now with the new span instead of waiting for the next
    // frame (the engine sends none for about 130 ms at each whole zoom level).
    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        QueueRefresh();
        if (e.PropertyName is nameof(MainViewModel.ZoomSlider) or nameof(MainViewModel.DialPosition)
            && _wired is { } vm && vm.AppSettings.RetroSpectrum)
        {
            SetZoomView(vm);
            Spectrum.InvalidateVisual();
        }
    }
}
