namespace SimpleHPSDR.ViewModels;

/// <summary>Diversity on the main window: the Div button beside Ant, and the
/// view model the Diversity window edits.</summary>
public sealed partial class MainViewModel
{
    private DiversityViewModel? _diversity;

    public DiversityViewModel Diversity => _diversity ??= new(() => IsConnected ? _client : null, this);

    /// <summary>The radio can do diversity: Protocol 2 with two ADCs, the same
    /// radios that have the Rx2 jack.</summary>
    public bool HasDiversity => HasRx2Jack && !IsUsbRadio;

    /// <summary>The Diversity window changed the Rx2 jack's attenuator: show
    /// it on the ATT control when that is acting on the jack.</summary>
    internal void JackAttSetFromDiversity()
    {
        if (AttOnRx2Jack) _ = ShowRx2JackAttAsync(baseline: true);
    }
}
