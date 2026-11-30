using Avalonia.Controls;

namespace SimpleHPSDR.Views;

/// <summary>
/// The retro layout: a drawn front panel in the style of a TS-950SDX, on the
/// same <see cref="ViewModels.MainViewModel"/> as the other layouts. A skin
/// only. The panel is laid out in RetroMainView.axaml; nothing is wired yet
/// (step 2 of the retro view plan).
/// </summary>
public partial class RetroMainView : UserControl
{
    public RetroMainView() => InitializeComponent();
}
