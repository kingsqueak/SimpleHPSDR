using SimpleHPSDR.Controls;
using SimpleHPSDR.ViewModels;

namespace SimpleHPSDR.Views;

/// <summary>Manual notches on a panadapter, the same in every layout: drag one
/// to move it, the wheel over one to widen or narrow it.</summary>
public static class NotchGestures
{
    public static void Wire(SpectrumView spectrum, Func<MainViewModel?> vm)
    {
        spectrum.NotchMoved += (i, hz) => vm()?.MoveNotch(i, hz);
        spectrum.NotchMoveEnded += _ => vm()?.NotchMoveEnded();
        spectrum.NotchWidthStepped += (i, steps) => vm()?.StepNotchWidth(i, steps);
    }
}
