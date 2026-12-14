using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleHPSDR.Contracts;
using SimpleHPSDR.Engine;

namespace SimpleHPSDR.ViewModels;

/// <summary>
/// Diversity reception: the radio's two receive inputs (the main antenna on
/// ADC0 and the Rx2 jack on ADC1) added together, one of them scaled (gain)
/// and turned (phase) first. With the right gain and phase a signal or a
/// noise source arriving from one direction cancels, or adds up.
///
/// One of these lives in the main view model: the Div button shows and sets
/// <see cref="On"/>, and the Diversity window edits the rest. Every change
/// goes to the engine at once (the engine keeps the settings between runs);
/// while a pad or slider is being dragged only the latest values are sent.
/// The once-a-second state poll shows what the engine has, except just after
/// an edit here, so a poll can't pull a control back mid-drag.
/// </summary>
public sealed partial class DiversityViewModel : ObservableObject
{
    public const double MaxGain = 5.0;
    private static readonly TimeSpan EditHold = TimeSpan.FromSeconds(1.5);

    private readonly Func<StationClient?> _client;
    private bool _showing, _sending, _dirty;
    private long _editedTicks;

    public DiversityViewModel(Func<StationClient?> client, MainViewModel? main = null)
    {
        _client = client;
        Main = main;
    }

    /// <summary>For the window: the main input's antenna buttons and the S-meter.</summary>
    public MainViewModel? Main { get; }

    [ObservableProperty] private bool _on;

    /// <summary>How much of the turned input is added: 1 = as it arrives.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GainText))]
    private double _gain = 1.0;

    /// <summary>How far the turned input is rotated, -180 to 180 degrees.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PhaseText))]
    private double _phaseDeg;

    /// <summary>The input left as it is: 0 = main antenna, 1 = Rx2 jack.
    /// Gain and phase act on the other one.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RefMain), nameof(RefJack), nameof(TurnedText))]
    private int _reference;

    /// <summary>What is heard: 0 = both combined, 1 = main antenna only,
    /// 2 = Rx2 jack only (to compare the two, or set their levels).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ListenBoth), nameof(ListenMain), nameof(ListenJack))]
    private int _listen;

    [ObservableProperty] private string _status = "";

    /// <summary>The Rx2 jack's own attenuator (the second ADC's), 0 to 31 dB.
    /// The main window's ATT only reaches it while a slice listens on the
    /// jack with diversity off, so the window has its own control.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(JackAttText))]
    private int _jackAttenDb;

    public string JackAttText => JackAttenDb == 0 ? "0 dB (none)" : $"{JackAttenDb} dB";
    private bool _showingJackAtt, _sendingJackAtt, _jackAttDirty;

    public bool RefMain { get => Reference == 0; set { if (value) Reference = 0; } }
    public bool RefJack { get => Reference == 1; set { if (value) Reference = 1; } }
    public bool ListenBoth { get => Listen == 0; set { if (value) Listen = 0; } }
    public bool ListenMain { get => Listen == 1; set { if (value) Listen = 1; } }
    public bool ListenJack { get => Listen == 2; set { if (value) Listen = 2; } }

    public string GainText => Gain <= 0 ? "off" : $"{20 * Math.Log10(Gain):+0.0;-0.0;0.0} dB";
    public string PhaseText => $"{PhaseDeg:+0;-0;0}°";
    public string TurnedText => Reference == 0
        ? "Gain and phase act on the Rx2 jack's signal."
        : "Gain and phase act on the main antenna's signal.";

    partial void OnOnChanged(bool value) => Edited();
    partial void OnGainChanged(double value) => Edited();
    partial void OnPhaseDegChanged(double value) => Edited();
    partial void OnReferenceChanged(int value) => Edited();
    partial void OnListenChanged(int value) => Edited();

    /// <summary>The engine's settings, from a state poll. Left alone while an
    /// edit here is on its way or was made a moment ago.</summary>
    public void Show(DiversityConfig? config)
    {
        if (_sending || _dirty || System.Diagnostics.Stopwatch.GetElapsedTime(_editedTicks) < EditHold) return;
        var c = config ?? new DiversityConfig();
        _showing = true;
        try
        {
            On = c.Enabled;
            Gain = Math.Clamp(c.Gain, 0, MaxGain);
            PhaseDeg = Math.Clamp(c.PhaseDeg, -180, 180);
            Reference = Math.Clamp(c.ReferenceRx, 0, 1);
            Listen = ListenOf(c.Output, Reference);
        }
        finally { _showing = false; }
    }

    /// <summary>The engine names the single-input outputs by role (reference
    /// or the turned "source"); here they are named by jack.</summary>
    internal static int ListenOf(DiversityOutput output, int reference) => output switch
    {
        DiversityOutput.Reference => 1 + reference,
        DiversityOutput.Source => 2 - reference,
        _ => 0,
    };

    internal static DiversityOutput OutputOf(int listen, int reference) =>
        listen == 0 ? DiversityOutput.Combined
        : listen - 1 == reference ? DiversityOutput.Reference
        : DiversityOutput.Source;

    internal DiversitySetRequest Request() => new(
        Enabled: On, Gain: Math.Clamp(Gain, 0, MaxGain), PhaseDeg: Math.Clamp(PhaseDeg, -180, 180),
        ReferenceRx: Reference, Output: OutputOf(Listen, Reference));

    private void Edited()
    {
        if (_showing) return;
        _editedTicks = System.Diagnostics.Stopwatch.GetTimestamp();
        _dirty = true;
        if (!_sending) _ = SendAsync();
    }

    // One request in flight at a time; a drag's in-between values are skipped.
    private async Task SendAsync()
    {
        _sending = true;
        try
        {
            while (_dirty)
            {
                _dirty = false;
                if (_client() is not { } client)
                {
                    Status = "Connect to a radio first.";
                    return;
                }
                try
                {
                    await client.SetDiversityAsync(Request());
                    Status = "";
                }
                catch (Exception e) { Status = e.Message; }
            }
        }
        finally { _sending = false; }
    }

    partial void OnJackAttenDbChanged(int value)
    {
        if (_showingJackAtt) return;
        _jackAttDirty = true;
        if (!_sendingJackAtt) _ = SendJackAttAsync();
    }

    /// <summary>Show the jack's attenuator without sending it back.</summary>
    public void ShowJackAtt(int db)
    {
        if (_sendingJackAtt || _jackAttDirty) return;
        _showingJackAtt = true;
        try { JackAttenDb = Math.Clamp(db, 0, 31); }
        finally { _showingJackAtt = false; }
    }

    /// <summary>Read the jack's attenuator from the engine: when the window
    /// opens or comes to the front.</summary>
    public async Task RefreshJackAttAsync()
    {
        if (_client() is not { } client) return;
        try { ShowJackAtt((await client.GetG2OptionsAsync()).Rx1AttenuatorDb); }
        catch (Exception) { }
    }

    private async Task SendJackAttAsync()
    {
        _sendingJackAtt = true;
        try
        {
            while (_jackAttDirty)
            {
                _jackAttDirty = false;
                if (_client() is not { } client)
                {
                    Status = "Connect to a radio first.";
                    return;
                }
                int db = Math.Clamp(JackAttenDb, 0, 31);
                try
                {
                    await client.SetG2OptionsAsync(adc1AttenDb: db);
                    Main?.JackAttSetFromDiversity();
                    Status = "";
                }
                catch (Exception e) { Status = e.Message; }
            }
        }
        finally { _sendingJackAtt = false; }
    }

    /// <summary>Turn the phase half a circle: a null becomes a peak, and back.</summary>
    [RelayCommand]
    private void Flip() => PhaseDeg = PhaseDeg > 0 ? PhaseDeg - 180 : PhaseDeg + 180;

    /// <summary>Back to a plain sum: gain 1, phase 0.</summary>
    [RelayCommand]
    private void Reset() => (Gain, PhaseDeg) = (1.0, 0.0);
}
