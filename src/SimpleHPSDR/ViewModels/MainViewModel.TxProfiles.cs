using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SimpleHPSDR.ViewModels;

/// <summary>The TX profile selector beside the filter buttons (desktop layouts).
/// Choosing one loads it at once, as in Config > TX Audio; while Config is open
/// the choice goes through it, so its page shows what loaded. Saving, deleting
/// and importing stay in Config.</summary>
public sealed partial class MainViewModel
{
    private SettingsViewModel? _settingsView;

    public ObservableCollection<Choice> TxProfileChoices { get; } = [];
    /// <summary>The button's text: the last profile loaded, or a dash when it no longer exists.</summary>
    [ObservableProperty] private string _txProfileLabel = "—";

    /// <summary>Read the saved profiles again and mark the last one loaded.</summary>
    public void RefreshTxProfiles()
    {
        var names = TxProfileStore.Names();
        if (!names.SequenceEqual(TxProfileChoices.Select(c => (string)c.Value)))
        {
            TxProfileChoices.Clear();
            foreach (var n in names)
                TxProfileChoices.Add(new Choice(n, n, c => ChooseTxProfile((string)c.Value)));
        }
        var last = _settings.LastTxProfile;
        Mark(TxProfileChoices, last ?? "");
        TxProfileLabel = last is not null && names.Contains(last) ? last : "—";
    }

    private void ChooseTxProfile(string name)
    {
        if (_settingsView is { } open) open.ChooseTxProfile(name);
        else _ = LoadTxProfileAsync(name);
    }

    private async Task LoadTxProfileAsync(string name)
    {
        if (!IsConnected)
        {
            Status = "Connect to a radio to load a TX profile.";
            RefreshTxProfiles();
            return;
        }
        if (TxProfileStore.Get(name) is not { } p)
        {
            Status = $"Profile \"{name}\" could not be read.";
            RefreshTxProfiles();
            return;
        }
        try
        {
            await TxProfileStore.ApplyAsync(_client!, _settings, p);
            _settings.LastTxProfile = name;
            _settings.Save();
            _cutsSent = null;   // the new cuts go to the other modes on the next check
            await FollowRxFilterAsync();
            Status = $"Loaded TX profile \"{name}\".";
        }
        catch (Exception ex)
        {
            Status = $"Profile not loaded: {ex.Message}";
        }
        RefreshTxProfiles();
    }
}
