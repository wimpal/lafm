using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lafm.Core.Settings;
using Lafm.Core.Subtitles;

namespace Lafm.App.ViewModels;

public sealed partial class SubtitleEditorViewModel : ObservableObject
{
    private List<SubtitleCue> _cues = [];
    private SubtitleFileSnapshot? _snapshot;
    private string _loadedPath = string.Empty;
    private string _videoPath = string.Empty;
    private AppSettings? _appSettings;
    private Action? _saveSettings;

    public ObservableCollection<SubtitleCueRowViewModel> CueRows { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    private bool _isDirty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private string _findText = string.Empty;

    [ObservableProperty]
    private string _replaceText = string.Empty;

    [ObservableProperty]
    private bool _matchCase;

    [ObservableProperty]
    private string _selectedLanguage = "en-US";

    [ObservableProperty]
    private ObservableCollection<string> _sidecarPaths = [];

    [ObservableProperty]
    private string _selectedSidecarPath = string.Empty;

    [ObservableProperty]
    private int _selectedCueIndex = -1;

    private int _lastFindCueIndex;
    private int _lastFindCharIndex;

    public event Action<int>? ScrollToCueRequested;

    public IReadOnlyList<string> AvailableLanguages { get; } = SubtitleLanguageHelper.GetAvailableLanguages();

    public string Title => IsDirty
        ? $"Edit subtitles — {Path.GetFileName(_loadedPath)} *"
        : $"Edit subtitles — {Path.GetFileName(_loadedPath)}";

    public bool LoadFile(string path)
    {
        try
        {
            var result = SubtitleFileService.Load(path);
            _cues = result.Cues;
            _snapshot = result.Snapshot;
            _loadedPath = path;

            CueRows.Clear();
            foreach (var cue in _cues)
            {
                var row = new SubtitleCueRowViewModel(cue);
                row.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(SubtitleCueRowViewModel.Text))
                        IsDirty = true;
                };
                CueRows.Add(row);
            }

            IsDirty = false;
            StatusMessage = $"Loaded {_cues.Count} cues.";

            var lang = SubtitleLanguageHelper.TryGetLanguageFromSrtPath(path);
            if (lang is not null)
                SelectedLanguage = lang;

            _lastFindCueIndex = 0;
            _lastFindCharIndex = 0;
            return true;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to load: {ex.Message}";
            return false;
        }
    }

    public void SetSidecarPaths(IEnumerable<string> paths)
    {
        SidecarPaths = new ObservableCollection<string>(paths);
        if (SidecarPaths.Count > 0)
            SelectedSidecarPath = SidecarPaths[0];
    }

    partial void OnSelectedSidecarPathChanged(string value)
    {
        if (!string.IsNullOrEmpty(value) && value != _loadedPath)
        {
            if (IsDirty)
            {
                var result = MessageBox.Show(
                    "You have unsaved changes. Discard them?",
                    "Unsaved changes",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (result != MessageBoxResult.Yes)
                {
                    OnPropertyChanged(nameof(SelectedSidecarPath));
                    return;
                }
            }
            LoadFile(value);
        }
    }

    [RelayCommand]
    private void Save()
    {
        if (_snapshot is null)
            return;

        try
        {
            SubtitleFileService.Save(_loadedPath, _cues, _snapshot);
            var newResult = SubtitleFileService.Load(_loadedPath);
            _snapshot = newResult.Snapshot;
            IsDirty = false;
            StatusMessage = $"Saved {_cues.Count} cues to {Path.GetFileName(_loadedPath)}.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Save failed: {ex.Message}";
            MessageBox.Show(ex.Message, "Save failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    private void DeleteSelectedCue()
    {
        if (SelectedCueIndex < 0 || SelectedCueIndex >= _cues.Count)
            return;

        var idx = SelectedCueIndex;
        _cues.RemoveAt(idx);
        CueRows.RemoveAt(idx);
        IsDirty = true;

        if (CueRows.Count > 0)
            SelectedCueIndex = Math.Min(idx, CueRows.Count - 1);

        StatusMessage = $"Deleted cue {idx + 1}. {CueRows.Count} cues remaining.";
    }

    [RelayCommand]
    private void FindNext()
    {
        if (string.IsNullOrEmpty(FindText))
            return;

        var result = SubtitleFindReplace.FindNext(_cues, FindText, MatchCase, _lastFindCueIndex, _lastFindCharIndex);
        if (result is null)
        {
            StatusMessage = "No match found.";
            return;
        }

        var r = result.Value;
        SelectedCueIndex = r.CueIndex;
        ScrollToCueRequested?.Invoke(r.CueIndex);
        _lastFindCueIndex = r.CueIndex;
        _lastFindCharIndex = r.CharIndex + r.Length;
        if (_lastFindCharIndex >= _cues[r.CueIndex].Text.Length)
        {
            _lastFindCueIndex = (r.CueIndex + 1) % _cues.Count;
            _lastFindCharIndex = 0;
        }
        StatusMessage = $"Found at cue {r.CueIndex + 1}, position {r.CharIndex}.";
    }

    [RelayCommand]
    private void ReplaceCurrent()
    {
        if (string.IsNullOrEmpty(FindText))
            return;

        var result = SubtitleFindReplace.FindNext(_cues, FindText, MatchCase, _lastFindCueIndex > 0 ? _lastFindCueIndex : 0, Math.Max(0, _lastFindCharIndex - FindText.Length));
        if (result is null)
        {
            StatusMessage = "No match to replace.";
            return;
        }

        var r = result.Value;
        SubtitleFindReplace.ReplaceSingle(_cues[r.CueIndex], r.CharIndex, r.Length, ReplaceText);
        CueRows[r.CueIndex].Text = _cues[r.CueIndex].Text;
        IsDirty = true;
        StatusMessage = $"Replaced at cue {r.CueIndex + 1}.";
        FindNext();
    }

    [RelayCommand]
    private void ReplaceAll()
    {
        if (string.IsNullOrEmpty(FindText))
            return;

        var count = SubtitleFindReplace.ReplaceAll(_cues, FindText, ReplaceText, MatchCase);
        if (count == 0)
        {
            StatusMessage = "No matches found.";
            return;
        }

        for (var i = 0; i < CueRows.Count; i++)
            CueRows[i].Text = _cues[i].Text;

        IsDirty = true;
        StatusMessage = $"Replaced {count} occurrence(s).";
    }

    public bool ConfirmDiscardIfDirty()
    {
        if (!IsDirty)
            return true;

        var result = MessageBox.Show(
            "You have unsaved changes. Close without saving?",
            "Unsaved changes",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        return result == MessageBoxResult.Yes;
    }

    public string LoadedPath => _loadedPath;
    public string VideoPath => _videoPath;

    public void SetVideoContext(string videoPath, AppSettings appSettings, Action saveSettings)
    {
        _videoPath = videoPath;
        _appSettings = appSettings;
        _saveSettings = saveSettings;
        RefreshIgnoreLexicon();
    }

    /// <summary>
    /// Raised when the ignore lexicon .lex file is written/updated so the window can
    /// re-apply CustomDictionaries on visible TextBoxes.
    /// </summary>
    public event Action<Uri>? IgnoreLexiconChanged;

    public Uri? IgnoreLexiconUri { get; private set; }

    public void AddSpellIgnoreWord(string word)
    {
        if (_appSettings is null || string.IsNullOrWhiteSpace(_videoPath))
            return;

        if (!SubtitleSpellIgnoreService.AddWord(_videoPath, word, _appSettings))
            return;

        _saveSettings?.Invoke();
        RefreshIgnoreLexicon();
        StatusMessage = $"Added \"{word.Trim()}\" to ignore list.";
    }

    public void AddGlobalSpellIgnoreWord(string word)
    {
        if (_appSettings is null)
            return;

        if (!SubtitleSpellIgnoreService.AddGlobalWord(word, _appSettings))
            return;

        _saveSettings?.Invoke();
        RefreshIgnoreLexicon();
        StatusMessage = $"Added \"{word.Trim()}\" to global ignore list.";
    }

    private void RefreshIgnoreLexicon()
    {
        if (_appSettings is null || string.IsNullOrWhiteSpace(_videoPath))
            return;

        var words = SubtitleSpellIgnoreService.GetWords(_videoPath, _appSettings);
        if (words.Count == 0)
        {
            IgnoreLexiconUri = null;
            return;
        }

        var lexPath = SubtitleSpellIgnoreService.WriteLexFile(_videoPath, _appSettings);
        IgnoreLexiconUri = new Uri(lexPath);
        IgnoreLexiconChanged?.Invoke(IgnoreLexiconUri);
    }
}
