namespace SimpleHPSDR.ViewModels;

/// <summary>Public doors onto helpers the G2 front panel already uses, for the
/// retro layout's keys (Views/RetroMainView.Wiring.cs). They call the existing
/// code and change nothing about what it does.</summary>
public sealed partial class MainViewModel
{
    /// <summary>The panel's B: pan A's second slice (A2), or with one slice per
    /// panadapter, B1. The same B as the G2 panel's A > B and SWAP keys.</summary>
    public static int SecondSlice => PanelSliceB;

    /// <summary>A=B: copy one slice's frequency to another (turning it on if
    /// needed), staying on the slice in use.</summary>
    public Task CopySliceToAsync(int from, int to) => CopySliceAsync(from, to);

    /// <summary>One filter button wider (-1) or narrower (+1) for the current mode.</summary>
    public void StepFilterPreset(int by) => StepFilter(by);

    /// <summary>A slice's own AF trim in dB (its volume slider's value).</summary>
    public double SliceAfDb(int rx) => rx is >= 0 and < MaxSlices ? _sliceAfRows[rx]?.Value ?? 0 : 0;

    /// <summary>Nudge a slice's AF trim, as the G2 panel's A/B AF knobs do.</summary>
    public void NudgeSliceAfDb(int rx, double delta) { if (rx is >= 0 and < MaxSlices) NudgeSliceAf(rx, delta); }

    /// <summary>The filter button in use (F1 to F5), or "" for a custom filter.</summary>
    public string FilterSlotName => Filters.FirstOrDefault(f => f.IsSelected)?.SlotName ?? "";
}
