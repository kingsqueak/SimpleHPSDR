using SimpleHPSDR.Engine;
using SimpleHPSDR.Contracts;

namespace SimpleHPSDR.ViewModels;

/// <summary>
/// Transverter bands, as in Thetis: while transverters are on, each enabled band in
/// Config > Station > Transverters gets a band button after 6 m, and the VFO, typed
/// frequencies and the digit wheel reach its RF range. The VFO shows the RF frequency
/// (144.200.000); the engine sets the radio to the IF.
/// </summary>
public sealed partial class MainViewModel
{
    private async Task LoadTransvertersAsync()
    {
        try { ShowTransverterBands(await _client!.GetTransverterAsync()); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { }
    }

    private void ShowTransverterBands(TransverterSettingsDto t)
    {
        for (int i = Bands.Count - 1; i >= 0; i--)
            if (Bands[i].Value is Band { Transverter: true }) Bands.RemoveAt(i);
        SimpleHPSDR.Band.SetTransverters(t);
        ShowReceiverBands();
        foreach (var b in SimpleHPSDR.Band.Transverters)
            Bands.Add(new Choice(b.Label, b, c => _ = SelectBandAsync((Band)c.Value)));
        SetVfoLocal(VfoHz);
    }

    /// <summary>The VHF and UHF band buttons, after 6 m, on a USB receiver that tunes there.</summary>
    private void ShowReceiverBands()
    {
        for (int i = Bands.Count - 1; i >= 0; i--)
            if (Bands[i].Value is Band b && SimpleHPSDR.Band.Vhf.Contains(b)) Bands.RemoveAt(i);
        int at = SimpleHPSDR.Band.All.Length;
        foreach (var b in SimpleHPSDR.Band.Receiver)
            Bands.Insert(at++, new Choice(b.Name, b, c => _ = SelectBandAsync((Band)c.Value)));
    }

    // The connected radio's limit, 0 for an HPSDR radio or none.
    private void SetReceiverMaxHz(long hz)
    {
        if (!SimpleHPSDR.Band.SetMaxHz(hz)) return;
        ShowReceiverBands();
        SetVfoLocal(VfoHz);
    }
}
