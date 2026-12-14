using Avalonia.Controls;

namespace SimpleHPSDR.Views;

/// <summary>The diversity phase and gain tool. It stays open beside the main
/// window; its view model lives in the main one, so closing it changes nothing.</summary>
public partial class DiversityWindow : Window
{
    public DiversityWindow()
    {
        InitializeComponent();
        // The Rx2 jack's attenuator can be changed from the main window too.
        Activated += (_, _) => _ = (DataContext as ViewModels.DiversityViewModel)?.RefreshJackAttAsync();
    }
}
