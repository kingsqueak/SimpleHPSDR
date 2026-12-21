using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleHPSDR.Controls;
using SimpleHPSDR.Contracts;

namespace SimpleHPSDR.ViewModels;

/// <summary>Everyday operating controls: RIT, XIT, VFO lock, A/B swap,
/// squelch, RX leveler, manual notches and band stacking. RIT is on slice A1
/// only (the engine's limit); XIT moves the transmit frequency.</summary>
public sealed partial class MainViewModel
{
    private const int OffsetStepHz = 10;
    private const long MaxOffsetHz = 99_999;
    private const double DefaultNotchHz = 100;

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(RitText))] private bool _ritOn;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(RitText))] private long _ritHz;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(XitText))] private bool _xitOn;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(XitText))] private long _xitHz;
    [ObservableProperty] private bool _vfoLocked;
    [ObservableProperty] private bool _squelchOn;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(SquelchText))] private double _squelchLevel;
    [ObservableProperty] private bool _squelchAdaptive = true;
    [ObservableProperty] private bool _rxLevelerOn;

    private Latest<long>? _ritSender, _xitSender;
    private Latest<int>? _squelchSender;
    private SquelchConfig _squelch = new();
    // What the squelch sender sends: the poll overwrites _squelch with the
    // engine's older value, which would lose the end of a slider drag.
    private SquelchConfig _squelchToSend = new();
    private bool _applyingOperating;
    private List<NotchDto> _notches = [];

    public string RitText => FormatOffset(RitHz);
    /// <summary>The engine's RIT is on slice A1 only.</summary>
    public bool RitUsable => ActiveRx == 0;
    public string XitText => FormatOffset(XitHz);
    public string SquelchText => $"{SquelchLevel:0}";

    // The engine's adaptive squelch opens at its noise floor plus a fixed
    // margin and ignores the level: the 20th percentile of the last 12
    // readings of received audio, slewed up slowly and down quickly. The app
    // doesn't get those readings, so the mark applies the same method to the
    // S-meter: a guide to the opening point, not the exact value. Fixed
    // squelch has no level in dBm, so there the mark is only the level's
    // place along the bar.
    private const double AdaptiveMarginDb = 2.5, FloorRiseDb = 0.25, FloorFallDb = 7;
    private readonly double[] _squelchWindow = new double[12];
    private int _squelchFill, _squelchIndex;
    private double _squelchFloor = double.NaN;
    [ObservableProperty] private double _squelchMark = double.NaN;

    private void TrackSquelchMark(double dbm)
    {
        if (!double.IsFinite(dbm)) return;
        _squelchWindow[_squelchIndex] = dbm;
        _squelchIndex = (_squelchIndex + 1) % _squelchWindow.Length;
        if (_squelchFill < _squelchWindow.Length) _squelchFill++;
        var recent = _squelchWindow[.._squelchFill];
        Array.Sort(recent);
        double floor = recent[(int)Math.Round((_squelchFill - 1) * 0.2)];
        _squelchFloor = double.IsNaN(_squelchFloor) ? floor
            : floor > _squelchFloor ? Math.Min(floor, _squelchFloor + FloorRiseDb)
            : Math.Max(floor, _squelchFloor - FloorFallDb);
        SquelchMark = !SquelchLit ? double.NaN
            : SquelchAdaptive ? _squelchFloor + AdaptiveMarginDb
            : SMeterBar.MinDbm + SquelchLevel / 100 * (SMeterBar.MaxDbm - SMeterBar.MinDbm);
    }

    private static string FormatOffset(long hz) => hz == 0 ? "0" : $"{hz:+0;-0}";

    /// <summary>Notches to draw on the panadapter.</summary>
    public IReadOnlyList<NotchMark> NotchMarks() =>
        [.. _notches.Select(n => new NotchMark((long)n.CenterHz, n.WidthHz, n.Active))];

    /// <summary>From engine state (connect and the 1 s poll).</summary>
    private void UpdateOperating(StateDto s)
    {
        if (IsTransmitting) _ = CheckBandPlanAsync(s);
        _applyingOperating = true;
        RitOn = s.RitEnabled;
        XitOn = s.XitEnabled;
        if (_ritSender is not { Busy: true }) RitHz = s.RitHz;
        if (_xitSender is not { Busy: true }) XitHz = s.XitHz;
        VfoLocked = s.VfoLocked;
        RxLevelerOn = s.RxLevelerEnabled;
        _agcOffsetDb = s.AgcOffsetDb;
        _squelch = s.Squelch ?? new SquelchConfig();
        SquelchOn = _squelch.Enabled;
        SquelchAdaptive = _squelch.Adaptive;
        if (_squelchSender is not { Busy: true }) SquelchLevel = _squelch.Level;
        _applyingOperating = false;
        UpdateRxEq(s);
    }

    [RelayCommand]
    private Task ToggleRitAsync() => Try(async () =>
    {
        await _client!.SetRitAsync(on: !RitOn);
        RitOn = !RitOn;
    });

    [RelayCommand]
    private Task ToggleXitAsync() => Try(async () =>
    {
        await _client!.SetXitAsync(on: !XitOn);
        XitOn = !XitOn;
    });

    /// <summary>Wheel over RIT: 10 Hz a click.</summary>
    public void NudgeRit(int clicks)
    {
        if (!IsConnected || clicks == 0) return;
        RitHz = Math.Clamp(RitHz + clicks * OffsetStepHz, -MaxOffsetHz, MaxOffsetHz);
        (_ritSender ??= new Latest<long>(hz => _client!.SetRitAsync(hz: hz))).Send(RitHz);
    }

    public void NudgeXit(int clicks)
    {
        if (!IsConnected || clicks == 0) return;
        XitHz = Math.Clamp(XitHz + clicks * OffsetStepHz, -MaxOffsetHz, MaxOffsetHz);
        (_xitSender ??= new Latest<long>(hz => _client!.SetXitAsync(hz: hz))).Send(XitHz);
    }

    // Through the wheel's senders, so a wheel value still on its way can't land after the 0.
    public void ClearRit()
    {
        if (!IsConnected) return;
        RitHz = 0;
        (_ritSender ??= new Latest<long>(hz => _client!.SetRitAsync(hz: hz))).Send(0);
    }

    public void ClearXit()
    {
        if (!IsConnected) return;
        XitHz = 0;
        (_xitSender ??= new Latest<long>(hz => _client!.SetXitAsync(hz: hz))).Send(0);
    }

    [RelayCommand]
    private Task ToggleVfoLockAsync() => Try(async () =>
    {
        await _client!.SetVfoLockAsync(!VfoLocked);
        VfoLocked = !VfoLocked;
        Status = VfoLocked ? "VFO locked." : "VFO unlocked.";
    });

    /// <summary>Swap the frequencies of slices A and B.</summary>
    [RelayCommand]
    private Task SwapSlicesAsync() => Try(async () =>
    {
        // The engine's swap exchanges receivers 0 and 1. With two slices per
        // panadapter receiver 1 is B1, so A1 and A2 are exchanged here instead.
        if (!TwoReceiversOnly)
        {
            int a2 = PanSecondary(0);
            if (!SliceOn(a2)) return;
            long a = RxHz(0), b = RxHz(a2);
            await _client!.SetVfoAsync(b, 0);
            await _client.SetVfoAsync(a, a2);
        }
        else await _client!.SwapVfosAsync();
        await MakeActiveAsync(ActiveRx);
    });

    [RelayCommand]
    private void ToggleSquelch()
    {
        SquelchOn = !SquelchOn;
        SendSquelch();
    }

    partial void OnSquelchLevelChanged(double value) => SendSquelch();
    partial void OnSquelchAdaptiveChanged(bool value)
    {
        SendSquelch();
        NoteBypassed();
    }
    partial void OnSquelchOnChanged(bool value) => NoteBypassed();
    partial void OnAnfOnChanged(bool value) => NoteBypassed();
    partial void OnRxLevelerOnChanged(bool value) => NoteBypassed();

    private void SendSquelch()
    {
        if (_applyingOperating || !IsConnected) return;
        _squelchSender ??= new Latest<int>(_ => _client!.SetSquelchAsync(_squelchToSend));
        _squelch = _squelch with { Enabled = SquelchOn, Level = (int)Math.Round(SquelchLevel), Adaptive = SquelchAdaptive };
        _squelchToSend = _squelch;
        _squelchSender.Send(_squelch.GetHashCode());
    }

    [RelayCommand]
    private Task ToggleRxLevelerAsync() => Try(async () =>
    {
        await _client!.SetRxLevelerAsync(!RxLevelerOn);
        RxLevelerOn = !RxLevelerOn;
    });

    // ---- notches --------------------------------------------------------

    [ObservableProperty] private bool _anfOn;
    /// <summary>The CW audio peak filter is on for the active receiver (it only runs in CW).</summary>
    [ObservableProperty] private bool _apfOn;

    /// <summary>A failure in a window's own handler, for the status line.</summary>
    public void ShowProblem(string message) => Status = message;

    /// <summary>The manual notches, for the ANF right-click panel.</summary>
    public ObservableCollection<NotchRow> NotchRows { get; } = [];
    public bool HasNotches => _notches.Count > 0;

    /// <summary>The next panadapter click places a notch instead of tuning.</summary>
    [ObservableProperty] private bool _placingNotch;
    private string _statusBeforePlacing = "";

    private async Task LoadNotchesAsync()
    {
        try { _notches = await _client!.GetNotchesAsync(); _notchesLoaded = true; }
        catch (Exception) { _notches = []; _notchesLoaded = false; }
        ShowNotchRows();
    }

    private void ShowNotchRows()
    {
        NotchRows.Clear();
        foreach (var n in _notches) NotchRows.Add(new NotchRow(n, SetNotchWidthAsync, RemoveNotchAsync));
        OnPropertyChanged(nameof(HasNotches));
    }

    [RelayCommand]
    private void PlaceNotch()
    {
        if (!IsConnected) return;
        if (PlacingNotch) { EndPlacingNotch(); return; }
        PlacingNotch = true;
        _statusBeforePlacing = Status;
        Status = "Click the panadapter to place a notch";
    }

    private void EndPlacingNotch()
    {
        if (!PlacingNotch) return;
        PlacingNotch = false;
        Status = _statusBeforePlacing;
    }

    /// <summary>A panadapter click: true if it placed a notch rather than tuning.</summary>
    public bool TryPlaceNotch(long hz)
    {
        if (!PlacingNotch) return false;
        EndPlacingNotch();
        _ = AddNotchAsync(hz);
        return true;
    }

    // False when the engine's notches couldn't be read: adding to the empty
    // local list would replace the saved ones, so read them again first.
    private bool _notchesLoaded;

    private async Task AddNotchAsync(long hz)
    {
        if (!_notchesLoaded) await LoadNotchesAsync();
        if (!_notchesLoaded)
        {
            Status = "Couldn't read the notches from the engine; try again.";
            return;
        }
        await SendNotchesAsync([.. _notches, new NotchDto(hz, DefaultNotchHz)]);
        ShowNotchRows();
    }

    private async Task RemoveNotchAsync(NotchRow row)
    {
        await SendNotchesAsync([.. _notches.Where(n => n != row.Notch)]);
        ShowNotchRows();
    }

    // Keeps the row, so the width box isn't replaced while it's in use.
    private async Task SetNotchWidthAsync(NotchRow row, double hz)
    {
        var wider = row.Notch with { WidthHz = hz };
        await SendNotchesAsync([.. _notches.Select(n => n == row.Notch ? wider : n)]);
        row.Notch = wider;
    }

    [RelayCommand]
    private async Task ClearNotchesAsync()
    {
        await SendNotchesAsync([]);
        ShowNotchRows();
    }

    private Task SendNotchesAsync(List<NotchDto> notches) => Try(async () =>
    {
        await _client!.SetNotchesAsync(notches);
        _notches = notches;
    });

    // ---- notches moved and sized on the panadapter ------------------------
    // A drag or the wheel changes the list here at once, so the panadapter
    // draws it where the pointer is, and sends it on at most every
    // NotchSendGapMs, latest wins: each send rebuilds WDSP's filter and saves
    // the engine's state, too much for every mouse move.
    private const int NotchSendGapMs = 120;
    private bool _notchSending, _notchSendAgain;

    /// <summary>A notch dragged on the panadapter to a new centre.</summary>
    public void MoveNotch(int index, long hz)
    {
        if (!IsConnected || (uint)index >= (uint)_notches.Count || hz <= 0) return;
        _notches = [.. _notches.Select((n, i) => i == index ? n with { CenterHz = hz } : n)];
        SendNotchesSoon();
    }

    /// <summary>The wheel over a notch: up widens it, down narrows it, one
    /// width at a time (a quick trackpad flick doesn't jump to the end).</summary>
    public void StepNotchWidth(int index, int steps)
    {
        if (!IsConnected || (uint)index >= (uint)_notches.Count) return;
        var n = _notches[index];
        double hz = NotchRow.StepWidth(n.WidthHz, Math.Sign(steps));
        if (hz == n.WidthHz) return;
        _notches = [.. _notches.Select((x, i) => i == index ? x with { WidthHz = hz } : x)];
        SendNotchesSoon();
        ShowNotchRows();
    }

    /// <summary>A notch drag ended: the panel's rows catch up.</summary>
    public void NotchMoveEnded() => ShowNotchRows();

    private void SendNotchesSoon()
    {
        _notchSendAgain = true;
        if (!_notchSending) _ = PumpNotchesAsync();
    }

    private async Task PumpNotchesAsync()
    {
        _notchSending = true;
        try
        {
            while (_notchSendAgain && _client is { } client)
            {
                _notchSendAgain = false;
                List<NotchDto> list = [.. _notches];
                await Try(() => client.SetNotchesAsync(list));
                await Task.Delay(NotchSendGapMs);
            }
        }
        finally { _notchSending = false; }
    }

    // ---- band stacking --------------------------------------------------

    /// <summary>Set a filter, lighting its button when it's one of them.</summary>
    private async Task ApplyFilterAsync(int low, int high)
    {
        if (Filters.FirstOrDefault(f => f.Preset.LowHz == low && f.Preset.HighHz == high) is { } slot)
            await SelectFilterAsync(slot);
        else
            DragFilter(low, high);
    }

    private string BandKey => SimpleHPSDR.Band.Find(VfoHz)?.Name ?? "GEN";

    /// <summary>Saved frequencies for the current band, newest first.</summary>
    public async Task<List<BandStackEntryDto>> BandStackAsync()
    {
        if (!IsConnected) return [];
        var all = await _client!.GetBandStackAsync();
        return [.. all.Where(e => e.Band == BandKey).OrderByDescending(e => e.UpdatedUtcMs)];
    }

    public Task SaveToBandStackAsync() => Try(async () =>
    {
        var (low, high) = CwFilterToSaved(Mode, FilterLowHz, FilterHighHz);
        await _client!.AddBandStackAsync(BandKey, new BandStackAddRequest(
            $"{VfoHz / 1e6:0.000000} {Mode}", VfoHz, Mode, low, high));
        Status = $"Saved {VfoHz / 1e6:0.000000} MHz {Mode}.";
    });

    public Task RecallBandStackAsync(BandStackEntryDto e) => Try(async () =>
    {
        TuneTo(e.Hz);
        if (e.Mode != Mode) await ChangeModeAsync(e.Mode);
        if (e is { FilterLowHz: { } low, FilterHighHz: { } high })
        {
            (low, high) = CwFilterFromSaved(e.Mode, low, high);
            await ApplyFilterAsync(low, high);
        }
    });

    public Task RemoveBandStackAsync(BandStackEntryDto e) => Try(() => _client!.RemoveBandStackAsync(e.Band, e.Id));
}
