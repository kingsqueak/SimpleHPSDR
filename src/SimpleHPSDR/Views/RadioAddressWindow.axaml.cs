using Avalonia.Controls;
using Avalonia.Interactivity;
using SimpleHPSDR.ViewModels;

namespace SimpleHPSDR.Views;

public partial class RadioAddressWindow : Window
{
    public RadioAddressWindow()
    {
        InitializeComponent();
        // Closing in the middle of an HL2's byte-by-byte write would leave it half done.
        Closing += (_, e) => e.Cancel = DataContext is RadioAddressViewModel { Busy: true };
        Closed += (_, _) => (DataContext as RadioAddressViewModel)?.StopWatching();
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
