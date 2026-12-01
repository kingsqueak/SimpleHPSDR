using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleHPSDR.Contracts;

namespace SimpleHPSDR.ViewModels;

/// <summary>One manual notch in the ANF right-click panel.</summary>
public sealed partial class NotchRow : ObservableObject
{
    // The panel's width choices, and the steps the wheel takes over a notch.
    private static readonly int[] WidthsHz = [20, 30, 50, 75, 100, 150, 200, 300, 400, 600, 800, 1000];
    public static string[] WidthNames { get; } = [.. WidthsHz.Select(w => $"{w} Hz")];

    /// <summary>The width <paramref name="steps"/> places along the list from
    /// <paramref name="hz"/> (a width between two counts as the nearer).</summary>
    public static double StepWidth(double hz, int steps)
    {
        int i = 0;
        for (int k = 1; k < WidthsHz.Length; k++)
            if (Math.Abs(WidthsHz[k] - hz) < Math.Abs(WidthsHz[i] - hz)) i = k;
        return WidthsHz[Math.Clamp(i + steps, 0, WidthsHz.Length - 1)];
    }

    private readonly Func<NotchRow, double, Task> _setWidth;

    public NotchDto Notch { get; set; }
    public string Frequency => $"{Notch.CenterHz / 1e6:0.000000} MHz";
    public IAsyncRelayCommand RemoveCommand { get; }

    [ObservableProperty] private int _widthIndex;

    public NotchRow(NotchDto notch, Func<NotchRow, double, Task> setWidth, Func<NotchRow, Task> remove)
    {
        Notch = notch;
        _setWidth = setWidth;
        _widthIndex = Array.IndexOf(WidthsHz, (int)notch.WidthHz);
        RemoveCommand = new AsyncRelayCommand(() => remove(this));
    }

    partial void OnWidthIndexChanged(int value)
    {
        if (value >= 0) _ = _setWidth(this, WidthsHz[value]);
    }
}
