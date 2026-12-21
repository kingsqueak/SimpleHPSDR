using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleHPSDR.Contracts;
using SimpleHPSDR.Engine;

namespace SimpleHPSDR.ViewModels;

/// <summary>Named TX audio profiles: choosing one loads it at once, "Save"
/// overwrites the chosen one, "Save as" makes a new one, "Default" is the
/// built-in starting point (see <see cref="TxAudioProfile.Default"/>).</summary>
public sealed partial class SettingsViewModel
{
    private bool _choosingProfile;

    [ObservableProperty] private string? _selectedTxProfile;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(TxProfileHint))]
    private bool _txProfileModified;
    [ObservableProperty] private string _newTxProfileName = "";

    public ObservableCollection<string> TxProfiles { get; } = [];
    /// <summary>The list or the loaded profile changed: the main window's selector follows.</summary>
    public event Action? TxProfilesChanged;

    /// <summary>Choose a profile from the main window while Config is open, so
    /// this page shows what loads.</summary>
    public void ChooseTxProfile(string name)
    {
        if (!TxProfiles.Contains(name)) RefreshProfileList(SelectedTxProfile);
        if (SelectedTxProfile == name) _ = LoadTxProfileAsync(name);
        else SelectedTxProfile = name;
    }
    public bool CanOverwriteProfile => SelectedTxProfile is { } n && !TxProfileStore.IsDefault(n);
    public string TxProfileHint => TxProfileModified ? "modified since loaded" : "";

    private void RefreshProfileList(string? select)
    {
        _choosingProfile = true;
        TxProfiles.Clear();
        foreach (var n in TxProfileStore.Names()) TxProfiles.Add(n);
        SelectedTxProfile = select is not null && TxProfiles.Contains(select) ? select : null;
        _choosingProfile = false;
        OnPropertyChanged(nameof(CanOverwriteProfile));
        OnPropertyChanged(nameof(CanExportProfile));
        TxProfilesChanged?.Invoke();
    }

    private void PopulateTxProfiles() =>
        RefreshProfileList(AppSettings?.LastTxProfile);

    partial void OnSelectedTxProfileChanged(string? value)
    {
        OnPropertyChanged(nameof(CanOverwriteProfile));
        OnPropertyChanged(nameof(CanExportProfile));
        if (_choosingProfile || value is null) return;
        _ = LoadTxProfileAsync(value);
    }

    /// <summary>Write the profile's full records to the engine, then show
    /// what the engine now has.</summary>
    private async Task LoadTxProfileAsync(string name)
    {
        if (TxProfileStore.Get(name) is not { } p || _txLoaded is not { } was)
        {
            Status = $"Profile \"{name}\" could not be read.";
            RevertProfileChoice();
            return;
        }
        if (_pending.Remove(Group.TxAudio, out var cts)) cts.Cancel();
        if (_pending.Remove(Group.SimpleStudio, out var studioCts)) studioCts.Cancel();
        await _applyGate.WaitAsync();
        try
        {
            await TxProfileStore.ApplyAsync(_client, AppSettings, p);
            OnPropertyChanged(nameof(TxFilterFollowsRx));
            var state = await _client.GetStateAsync();
            _populating = true;
            try
            {
                PopulateTxAudio(state);
            }
            finally { _populating = false; }
            TxProfileModified = false;
            if (AppSettings is { } app)
            {
                app.LastTxProfile = name;
                app.Save();
            }
            TxProfilesChanged?.Invoke();
            Status = $"Loaded TX profile \"{name}\".";
        }
        catch (Exception ex)
        {
            Status = $"Profile not loaded: {ex.Message}";
            // Save must not write this page into the profile that failed.
            RevertProfileChoice();
            try
            {
                var state = await _client.GetStateAsync();
                _populating = true;
                try { PopulateTxAudio(state); }
                finally { _populating = false; }
                TxProfileModified = true;   // the engine may hold part of the failed profile
            }
            catch (Exception) { }
        }
        finally
        {
            _applyGate.Release();
        }
    }

    /// <summary>Back to the last profile that loaded, without loading it.</summary>
    private void RevertProfileChoice()
    {
        _choosingProfile = true;
        var last = AppSettings?.LastTxProfile;
        SelectedTxProfile = last is not null && TxProfiles.Contains(last) ? last : null;
        _choosingProfile = false;
        OnPropertyChanged(nameof(CanOverwriteProfile));
        OnPropertyChanged(nameof(CanExportProfile));
    }

    private TxAudioProfile SnapshotProfile(string name)
    {
        var was = _txLoaded!;
        return new TxAudioProfile(name,
            (int)Math.Round(TxLowCutHz), (int)Math.Round(TxHighCutHz),
            BuildLeveling(was), Math.Round(LevelerMaxGainDb, 1), BuildEq(),
            BuildCfc(was), BuildDexp(was), BuildPhaseRotator(was), (int)Math.Round(ReleaseDelayMs),
            ParametricEqOn ? SnapshotParametric() : null, TxFilterFollowsRx, BuildSimpleExpander(was),
            HasSimpleStudio ? Studio.ToConfig() : null);
    }

    [RelayCommand]
    private void SaveTxProfile()
    {
        if (SelectedTxProfile is not { } name || TxProfileStore.IsDefault(name)) return;
        SaveProfile(name);
    }

    [RelayCommand]
    private void SaveTxProfileAs()
    {
        var name = NewTxProfileName.Trim();
        if (name.Length == 0)
        {
            Status = "Type a name for the new profile first.";
            return;
        }
        if (TxProfileStore.IsDefault(name))
        {
            Status = "\"Default\" is built in; choose another name.";
            return;
        }
        if (TxProfileStore.NameClashes(name))
        {
            Status = $"Another profile already uses the file name \"{name}\" maps to; choose a different name.";
            return;
        }
        SaveProfile(name);
        NewTxProfileName = "";
    }

    private void SaveProfile(string name)
    {
        if (_txLoaded is null) return;
        try
        {
            TxProfileStore.Save(SnapshotProfile(name));
            RefreshProfileList(name);
            TxProfileModified = false;
            if (AppSettings is { } app)
            {
                app.LastTxProfile = name;
                app.Save();
            }
            Status = $"Saved TX profile \"{name}\".";
        }
        catch (Exception ex)
        {
            Status = $"Profile not saved: {ex.Message}";
        }
    }

    public bool CanExportProfile => SelectedTxProfile is not null;

    /// <summary>Export the chosen profile to a file (the window picks where).</summary>
    public async Task ExportTxProfileAsync(Stream stream, string fileName)
    {
        if (SelectedTxProfile is not { } name) return;
        try
        {
            await TxProfileStore.ExportAsync(name, stream);
            Status = TxProfileModified
                ? $"Exported \"{name}\" to {fileName} as it was last saved, without your changes since."
                : $"Exported \"{name}\" to {fileName}.";
        }
        catch (Exception ex) { Status = $"Profile not exported: {ex.Message}"; }
    }

    /// <summary>Import a profile file, add it to the list and load it.</summary>
    public async Task ImportTxProfileAsync(Stream stream)
    {
        try
        {
            var name = await TxProfileStore.ImportAsync(stream);
            RefreshProfileList(name);   // shown as chosen without loading it twice
            await LoadTxProfileAsync(name);
            if (Status.StartsWith("Loaded", StringComparison.Ordinal))
                Status = $"Imported TX profile \"{name}\" and loaded it.";
        }
        catch (Exception ex) { Status = $"Profile not imported: {ex.Message}"; }
    }

    [RelayCommand]
    private void DeleteTxProfile()
    {
        if (SelectedTxProfile is not { } name || TxProfileStore.IsDefault(name)) return;
        try { TxProfileStore.Delete(name); }
        catch (Exception ex)
        {
            Status = $"Profile not deleted: {ex.Message}";
            return;
        }
        RefreshProfileList(null);
        Status = $"Deleted TX profile \"{name}\". Current settings are unchanged.";
    }
}
