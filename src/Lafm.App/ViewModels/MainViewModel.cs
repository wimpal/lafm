using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Lafm.Core.Media;
using Lafm.Core.Naming;
using Lafm.Core.Parsing;
using Lafm.Core.Rename;
using Lafm.Core.Settings;
using Lafm.App;
using Lafm.App.Services;
using Lafm.Core.Transfer;

namespace Lafm.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly SettingsStore _settingsStore = new();
    private readonly RenameService _renameService = new();
    private readonly UndoService _undoService = new();
    private readonly RobocopyTransferService _transferService = new();
    private readonly FolderTreeService _treeService = new();

    private AppSettings _settings = new();
    private string? _selectedFolderPath;
    private MediaSelectionKind _selectionKind;
    private bool _isPreviewNameManual;
    private bool _suppressPreviewNameCallback;
    private bool _suppressNasDestinationCallback;

    private readonly HashSet<string> _stagedCopyFolders = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _nasParentOverrides = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IReadOnlyList<NasDestination>> _nasContainerFoldersByRoot = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _nasLoadCts;
    private string? _lastPcSelectedPath;
    private string? _lastNasSelectedPath;

    public ObservableCollection<FolderTreeNodeViewModel> PcTreeRoots { get; } = [];
    public ObservableCollection<FolderTreeNodeViewModel> NasTreeRoots { get; } = [];
    public ObservableCollection<TokenViewModel> MovieTokens { get; } = [];
    public ObservableCollection<EpisodeRowViewModel> EpisodeRows { get; } = [];
    public ObservableCollection<NasDestination> NasDestinations { get; } = [];

    [ObservableProperty]
    private string _previewName = string.Empty;

    [ObservableProperty]
    private string _statusMessage = "Configure paths in Settings to begin.";

    [ObservableProperty]
    private string? _yearOverride;

    [ObservableProperty]
    private bool _missingYearWarning;

    [ObservableProperty]
    private bool _showMoviePanel;

    [ObservableProperty]
    private bool _showSeasonPanel;

    [ObservableProperty]
    private bool _showSeriesPanel;

    [ObservableProperty]
    private bool _showFolderRenamePanel;

    [ObservableProperty]
    private string _showName = string.Empty;

    [ObservableProperty]
    private string _seasonFolderName = string.Empty;

    [ObservableProperty]
    private string? _selectedTreePath;

    [ObservableProperty]
    private bool _canUndo;

    [ObservableProperty]
    private bool _showTransferProgress;

    [ObservableProperty]
    private double _transferPercent;

    [ObservableProperty]
    private bool _isTransferIndeterminate;

    [ObservableProperty]
    private string _transferMessage = string.Empty;

    [ObservableProperty]
    private string _transferCurrentFile = string.Empty;

    [ObservableProperty]
    private string _transferFilesLabel = string.Empty;

    [ObservableProperty]
    private string _transferBytesLabel = string.Empty;

    [ObservableProperty]
    private string _transferSpeedLabel = string.Empty;

    [ObservableProperty]
    private string _transferPhaseLabel = string.Empty;

    [ObservableProperty]
    private string _transferCurrentItem = string.Empty;

    [ObservableProperty]
    private double _transferJobPercent;

    [ObservableProperty]
    private string _transferOverallLabel = string.Empty;

    [ObservableProperty]
    private string _transferJobPercentLabel = string.Empty;

    [ObservableProperty]
    private string _transferBatchBytesLabel = string.Empty;

    [ObservableProperty]
    private bool _canCancelTransfer;

    private CancellationTokenSource? _transferCts;

    [ObservableProperty]
    private int _focusedTokenIndex;

    [ObservableProperty]
    private NasDestination? _selectedNasDestination;

    [ObservableProperty]
    private string _stagedCopySummary = string.Empty;

    [ObservableProperty]
    private MediaLibrarySource _activeLibrarySource = MediaLibrarySource.Pc;

    public bool IsPcLibraryActive => ActiveLibrarySource == MediaLibrarySource.Pc;

    public bool ShowStagedCopyUi => IsPcLibraryActive && _stagedCopyFolders.Count > 0;

    public event Action<FolderTreeNodeViewModel>? TreeNodeSelectRequested;
    public event Action? RequestFocusTree;
    public event Action? RequestFocusPreviewName;

    public MainViewModel() => LoadSettingsAndTree();

    private void LoadSettingsAndTree()
    {
        _settings = _settingsStore.Load();
        BuildTreeRoots(PcTreeRoots, _settings.PcMoviesPath, _settings.PcSeriesPath);
        BuildTreeRoots(NasTreeRoots, _settings.NasMoviesPath, _settings.NasShowsPath);
        UpdateStatusForActiveLibrary();
    }

    private static void BuildTreeRoots(
        ObservableCollection<FolderTreeNodeViewModel> roots,
        string moviesPath,
        string seriesPath)
    {
        roots.Clear();

        if (!string.IsNullOrWhiteSpace(moviesPath))
            roots.Add(new FolderTreeNodeViewModel("Movies", moviesPath, true));

        if (!string.IsNullOrWhiteSpace(seriesPath))
            roots.Add(new FolderTreeNodeViewModel("Series", seriesPath, true));
    }

    private ObservableCollection<FolderTreeNodeViewModel> GetActiveTreeRoots() =>
        ActiveLibrarySource == MediaLibrarySource.Pc ? PcTreeRoots : NasTreeRoots;

    private void UpdateStatusForActiveLibrary()
    {
        var activeRoots = GetActiveTreeRoots();
        if (PcTreeRoots.Count == 0 && NasTreeRoots.Count == 0)
        {
            StatusMessage = "Set PC or NAS paths in Settings.";
            return;
        }

        if (activeRoots.Count == 0)
        {
            StatusMessage = ActiveLibrarySource == MediaLibrarySource.Pc
                ? "Set PC Movies and Series paths in Settings."
                : "Set NAS Movies and Shows paths in Settings.";
            return;
        }

        StatusMessage = "Keyboard: Ctrl+Enter apply & next · Space toggle token · 1-9 token · B blacklist · Ctrl+↑/↓ folder";
    }

    partial void OnActiveLibrarySourceChanged(MediaLibrarySource value)
    {
        OnPropertyChanged(nameof(IsPcLibraryActive));
        OnPropertyChanged(nameof(ShowStagedCopyUi));
        UpdateStatusForActiveLibrary();

        var path = value == MediaLibrarySource.Pc ? _lastPcSelectedPath : _lastNasSelectedPath;
        if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
            NavigateToMediaFolder(path);
        else
            ClearDetailPanel();
    }

    private void ClearDetailPanel()
    {
        _selectedFolderPath = null;
        SelectedTreePath = null;
        ShowMoviePanel = false;
        ShowSeriesPanel = false;
        ShowSeasonPanel = false;
        ShowFolderRenamePanel = false;
        MovieTokens.Clear();
        EpisodeRows.Clear();
        PreviewName = string.Empty;
    }

    partial void OnFocusedTokenIndexChanged(int value) => UpdateTokenFocusHighlight();

    private void UpdateTokenFocusHighlight()
    {
        for (var i = 0; i < MovieTokens.Count; i++)
            MovieTokens[i].SetKeyboardFocused(i == FocusedTokenIndex);
    }

    private void ResetTokenFocus()
    {
        FocusedTokenIndex = MovieTokens.Count > 0 ? 0 : -1;
        UpdateTokenFocusHighlight();
    }

    partial void OnSelectedTreePathChanged(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return;

        SelectFolder(value);
    }

    private void EnsureNodeLoaded(FolderTreeNodeViewModel node)
    {
        if (!node.IsLoaded)
        {
            LoadChildren(node);
            node.IsLoaded = true;
        }
    }

    private void RefreshParentAndSelect(string newFolderPath)
    {
        var parentPath = Directory.GetParent(newFolderPath)?.FullName;
        if (parentPath is null)
        {
            SelectFolder(newFolderPath);
            return;
        }

        _treeService.EnsurePathExpanded(GetActiveTreeRoots(), parentPath, EnsureNodeLoaded);
        var parentNode = _treeService.FindNodeByPath(GetActiveTreeRoots(), parentPath);
        if (parentNode is null)
        {
            SelectFolder(newFolderPath);
            return;
        }

        parentNode.Children.Clear();
        parentNode.IsLoaded = false;
        LoadChildren(parentNode);
        parentNode.IsLoaded = true;
        parentNode.IsExpanded = true;

        foreach (var root in GetActiveTreeRoots())
        {
            if (newFolderPath.StartsWith(root.FullPath, StringComparison.OrdinalIgnoreCase))
                root.IsExpanded = true;
        }

        var newNode = _treeService.FindNodeByPath(GetActiveTreeRoots(), newFolderPath);
        if (newNode is not null)
            TreeNodeSelectRequested?.Invoke(newNode);

        _selectedFolderPath = newFolderPath;
        SelectFolder(newFolderPath);
    }

    private void RefreshParentChildren(string folderPath)
    {
        var parentPath = Directory.GetParent(folderPath)?.FullName;
        if (parentPath is null)
            return;

        RefreshNodeChildren(parentPath);
    }

    private void RefreshNodeChildren(string nodePath)
    {
        _treeService.EnsurePathExpanded(GetActiveTreeRoots(), nodePath, EnsureNodeLoaded);
        var node = _treeService.FindNodeByPath(GetActiveTreeRoots(), nodePath);
        if (node is null)
            return;

        node.Children.Clear();
        node.IsLoaded = false;
        LoadChildren(node);
        node.IsLoaded = true;
        node.IsExpanded = true;
    }

    private void SelectFolder(string path)
    {
        _selectedFolderPath = path;
        if (IsPcLibraryActive)
            _lastPcSelectedPath = path;
        else
            _lastNasSelectedPath = path;

        _selectionKind = MediaItemDetector.ClassifyPath(path, _settings);

        ShowMoviePanel = _selectionKind == MediaSelectionKind.MovieFolder;
        ShowSeriesPanel = _selectionKind == MediaSelectionKind.ShowFolder;
        ShowSeasonPanel = _selectionKind == MediaSelectionKind.SeasonFolder;
        ShowFolderRenamePanel = ShowMoviePanel || ShowSeriesPanel;

        if (ShowMoviePanel)
            LoadMovie(path);
        else if (ShowSeriesPanel)
            LoadShowFolder(path);
        else if (ShowSeasonPanel)
            LoadSeason(path);
        else
        {
            MovieTokens.Clear();
            EpisodeRows.Clear();
            PreviewName = string.Empty;
        }
    }

    private void LoadShowFolder(string folderPath)
    {
        MovieTokens.Clear();
        EpisodeRows.Clear();
        LoadNasDestinations(folderPath);

        var stem = Path.GetFileName(folderPath);
        var tokens = FilenameTokenizer.Tokenize(stem);
        TokenBlacklist.Apply(tokens, _settings.TokenBlacklist);
        foreach (var t in tokens)
            MovieTokens.Add(CreateTokenViewModel(t));

        YearOverride = FilenameTokenizer.GetYearFromTokens(tokens)?.ToString();
        _isPreviewNameManual = false;
        RefreshMoviePreview();
        ResetTokenFocus();
        StatusMessage = $"Series: {stem}";
    }

    private void LoadMovie(string folderPath)
    {
        MovieTokens.Clear();
        EpisodeRows.Clear();

        var video = MediaItemDetector.GetPrimaryVideoFile(folderPath, _settings);
        if (video is null)
        {
            StatusMessage = "No video file in this folder.";
            return;
        }

        var isCollection = MediaItemDetector.IsMovieCollectionFolder(folderPath, _settings);
        var stem = isCollection
            ? Path.GetFileName(folderPath)
            : Path.GetFileNameWithoutExtension(video);
        var tokens = FilenameTokenizer.Tokenize(stem);
        TokenBlacklist.Apply(tokens, _settings.TokenBlacklist);
        foreach (var t in tokens)
            MovieTokens.Add(CreateTokenViewModel(t));

        YearOverride = FilenameTokenizer.GetYearFromTokens(tokens)?.ToString();
        _isPreviewNameManual = false;
        RefreshMoviePreview();
        ResetTokenFocus();
        LoadNasDestinations(folderPath);
        StatusMessage = isCollection
            ? $"Movie collection: {Path.GetFileName(folderPath)}"
            : $"Movie: {Path.GetFileName(folderPath)}";
    }

    private void LoadNasDestinations(string folderPath)
    {
        if (!IsPcLibraryActive)
            return;

        _ = LoadNasDestinationsAsync(folderPath);
    }

    private async Task LoadNasDestinationsAsync(string folderPath)
    {
        _nasLoadCts?.Cancel();
        _nasLoadCts?.Dispose();
        _nasLoadCts = new CancellationTokenSource();
        var ct = _nasLoadCts.Token;

        var nasRoot = NasPathMapper.GetNasRoot(folderPath, _settings);
        var defaultParent = string.IsNullOrEmpty(nasRoot)
            ? string.Empty
            : NasPathMapper.GetDefaultNasParentFolder(folderPath, _settings);

        ApplyNasDestinations(
            folderPath,
            NasDestinationResolver.BuildCandidateList(nasRoot ?? string.Empty, defaultParent, []));

        if (string.IsNullOrEmpty(nasRoot))
            return;

        if (!_nasContainerFoldersByRoot.TryGetValue(nasRoot, out var containers))
        {
            try
            {
                containers = await Task.Run(
                    () => NasDestinationResolver.ScanNasContainerFolders(nasRoot),
                    ct).ConfigureAwait(true);
                _nasContainerFoldersByRoot[nasRoot] = containers;
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        if (ct.IsCancellationRequested)
            return;

        ApplyNasDestinations(
            folderPath,
            NasDestinationResolver.BuildCandidateList(nasRoot, defaultParent, containers));
    }

    private void ApplyNasDestinations(string folderPath, IReadOnlyList<NasDestination> candidates)
    {
        NasDestinations.Clear();
        foreach (var dest in candidates)
            NasDestinations.Add(dest);

        _suppressNasDestinationCallback = true;
        if (_nasParentOverrides.TryGetValue(NormalizeFolderKey(folderPath), out var savedParent))
        {
            var existing = NasDestinations.FirstOrDefault(d =>
                string.Equals(d.FullPath, savedParent, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                SelectedNasDestination = existing;
            }
            else
            {
                var nasRoot = NasPathMapper.GetNasRoot(folderPath, _settings);
                var relative = nasRoot is not null
                    ? Path.GetRelativePath(nasRoot, savedParent)
                    : Path.GetFileName(savedParent);
                if (relative == ".")
                    relative = Path.GetFileName(savedParent);

                var custom = new NasDestination(savedParent, relative, false);
                NasDestinations.Add(custom);
                SelectedNasDestination = custom;
            }
        }
        else
        {
            SelectedNasDestination = NasDestinations.FirstOrDefault(d => d.IsDefault)
                ?? NasDestinations.FirstOrDefault();
        }

        _suppressNasDestinationCallback = false;
    }

    private void ClearNasDestinationCache() => _nasContainerFoldersByRoot.Clear();

    partial void OnSelectedNasDestinationChanged(NasDestination? value)
    {
        if (_suppressNasDestinationCallback || _selectedFolderPath is null || value is null)
            return;

        PersistNasDestinationForCurrentFolder();
        StageFolderForCopy(_selectedFolderPath);
    }

    private void PersistNasDestinationForCurrentFolder()
    {
        if (_selectedFolderPath is null || SelectedNasDestination is null)
            return;

        var key = NormalizeFolderKey(_selectedFolderPath);
        if (SelectedNasDestination.IsDefault)
            _nasParentOverrides.Remove(key);
        else
            _nasParentOverrides[key] = SelectedNasDestination.FullPath;
    }

    private void StageFolderForCopy(string folderPath)
    {
        if (!IsPcLibraryActive)
            return;

        _stagedCopyFolders.Add(NormalizeFolderKey(folderPath));
        UpdateStagedCopySummary();
    }

    private void UpdateStagedCopySummary()
    {
        StagedCopySummary = _stagedCopyFolders.Count > 0
            ? $"{_stagedCopyFolders.Count} staged for NAS copy"
            : string.Empty;
        OnPropertyChanged(nameof(ShowStagedCopyUi));
    }

    [RelayCommand]
    private void ClearStagedCopy()
    {
        _stagedCopyFolders.Clear();
        UpdateStagedCopySummary();
        StatusMessage = "Cleared staged copy queue.";
    }

    [RelayCommand]
    private void RefreshNasDestinations()
    {
        ClearNasDestinationCache();
        if (_selectedFolderPath is not null)
            LoadNasDestinations(_selectedFolderPath);
    }

    private static string NormalizeFolderKey(string path) =>
        Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

    private List<string> ListCopyCandidates(string selectedPath) =>
        TransferScopeResolver.ResolveSelectionCandidates(selectedPath, _settings).ToList();

    private bool IsStagedForCopyCandidate(string candidatePath)
    {
        var key = NormalizeFolderKey(candidatePath);
        if (_stagedCopyFolders.Contains(key))
            return true;

        return _stagedCopyFolders.Any(staged =>
            staged.StartsWith(key + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
    }

    private List<CopySelectionItem> BuildCopySelectionItems(IReadOnlyList<string> candidatePaths)
    {
        var hasStaged = candidatePaths.Any(IsStagedForCopyCandidate);

        return candidatePaths
            .Select(path => new CopySelectionItem
            {
                FullPath = path,
                DisplayName = Path.GetFileName(path),
                IsSelected = hasStaged
                    ? IsStagedForCopyCandidate(path)
                    : true
            })
            .OrderBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private bool TryPickFoldersToCopy(IReadOnlyList<string> candidates, out List<string> selectedFolders)
    {
        selectedFolders = [];

        if (candidates.Count == 0)
            return false;

        if (candidates.Count == 1)
        {
            selectedFolders.Add(candidates[0]);
            return true;
        }

        var items = BuildCopySelectionItems(candidates);
        var jobLabel = TransferScopeResolver.GetJobTypeLabel(candidates[0], _settings).ToLowerInvariant();
        var stagedCount = items.Count(i => i.IsSelected);
        var prompt = stagedCount > 0 && stagedCount < items.Count
            ? $"Select {jobLabel} folders to copy. Staged items are pre-selected ({stagedCount} of {items.Count})."
            : $"Select {jobLabel} folders to copy ({items.Count} available).";

        var dlg = new CopyToNasDialog(items, prompt)
        {
            Owner = Application.Current.MainWindow
        };

        if (dlg.ShowDialog() != true)
            return false;

        selectedFolders = dlg.SelectedFolders.ToList();
        return selectedFolders.Count > 0;
    }

    private Dictionary<string, string> BuildNasOverridesForFolders(IReadOnlyList<string> folders)
    {
        var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in folders)
        {
            if (_nasParentOverrides.TryGetValue(NormalizeFolderKey(folder), out var nasParent))
                overrides[NormalizeFolderKey(folder)] = nasParent;
        }

        return overrides;
    }

    private void RemoveStagedFoldersAfterCopy(IReadOnlyList<string> copiedJobFolders)
    {
        foreach (var staged in _stagedCopyFolders.ToList())
        {
            if (copiedJobFolders.Any(copied =>
                    string.Equals(staged, NormalizeFolderKey(copied), StringComparison.OrdinalIgnoreCase)
                    || copied.StartsWith(staged + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            {
                _stagedCopyFolders.Remove(staged);
            }
        }

        UpdateStagedCopySummary();
    }

    [RelayCommand]
    private void BrowseNasDestination()
    {
        if (_selectedFolderPath is null)
            return;

        var nasRoot = NasPathMapper.GetNasRoot(_selectedFolderPath, _settings);
        if (string.IsNullOrEmpty(nasRoot))
        {
            MessageBox.Show(
                "Configure NAS paths in Settings first.",
                "NAS destination",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var dlg = new OpenFolderDialog();
        if (Directory.Exists(nasRoot))
            dlg.InitialDirectory = nasRoot;

        if (dlg.ShowDialog() != true)
            return;

        var chosen = Path.GetFullPath(dlg.FolderName);
        if (!NasDestinationResolver.IsValidNasParent(chosen, _selectedFolderPath, _settings))
        {
            MessageBox.Show(
                "That folder is not under the configured NAS path for this item.",
                "NAS destination",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var existing = NasDestinations.FirstOrDefault(d =>
            string.Equals(d.FullPath, chosen, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            SelectedNasDestination = existing;
            return;
        }

        var defaultParent = NasPathMapper.GetDefaultNasParentFolder(_selectedFolderPath, _settings);
        var isDefault = string.Equals(chosen, defaultParent, StringComparison.OrdinalIgnoreCase);
        var relative = Path.GetRelativePath(nasRoot, chosen);
        if (relative == ".")
            relative = Path.GetFileName(nasRoot);

        var dest = new NasDestination(
            chosen,
            isDefault ? $"(default) {relative}" : relative,
            isDefault);
        NasDestinations.Add(dest);
        SelectedNasDestination = dest;
    }

    private void RefreshMoviePreview()
    {
        int? year = int.TryParse(YearOverride, out var y) ? y : null;
        var result = MovieNamingBuilder.Build(MovieTokens.Select(t => t.Model), year);
        MissingYearWarning = result.MissingYearWarning;

        if (_isPreviewNameManual)
            return;

        _suppressPreviewNameCallback = true;
        PreviewName = result.BaseName;
        _suppressPreviewNameCallback = false;
    }

    partial void OnPreviewNameChanged(string value)
    {
        if (!_suppressPreviewNameCallback && ShowFolderRenamePanel)
            _isPreviewNameManual = true;
    }

    partial void OnYearOverrideChanged(string? value) => RefreshMoviePreview();

    [RelayCommand]
    private void ResetPreviewFromTokens()
    {
        _isPreviewNameManual = false;
        RefreshMoviePreview();
    }

    private TokenViewModel CreateTokenViewModel(Token token)
    {
        var vm = new TokenViewModel(token);
        vm.SetBlacklistProvider(() => _settings.TokenBlacklist);
        return vm;
    }

    private void ApplyBlacklistEverywhere()
    {
        TokenBlacklist.Apply(MovieTokens.Select(t => t.Model), _settings.TokenBlacklist);
        foreach (var tvm in MovieTokens)
        {
            if (TokenBlacklist.IsBlacklisted(tvm.Text, _settings.TokenBlacklist))
                tvm.IsExcluded = true;
            tvm.NotifyBlacklistChanged();
        }

        foreach (var row in EpisodeRows)
        {
            TokenBlacklist.Apply(row.Tokens, _settings.TokenBlacklist);
        }
    }

    [RelayCommand]
    private void AddTokenToBlacklist(TokenViewModel? token)
    {
        if (token is null)
            return;

        var entry = TokenBlacklist.NormalizeToken(token.Text);
        if (entry.Length == 0)
            return;

        if (!TokenBlacklist.ContainsEntry(_settings.TokenBlacklist, entry))
            _settings.TokenBlacklist.Add(entry);

        _settingsStore.Save(_settings);
        ApplyBlacklistEverywhere();

        if (ShowMoviePanel || ShowSeriesPanel)
            RefreshMoviePreview();
        else if (ShowSeasonPanel)
            SyncSeasonFromMovieTokens();

        StatusMessage = $"Added \"{entry}\" to blacklist.";
    }

    [RelayCommand]
    private void RemoveTokenFromBlacklist(TokenViewModel? token)
    {
        if (token is null)
            return;

        var entry = TokenBlacklist.NormalizeToken(token.Text);
        _settings.TokenBlacklist.RemoveAll(s =>
            string.Equals(TokenBlacklist.NormalizeToken(s), entry, StringComparison.OrdinalIgnoreCase));

        _settingsStore.Save(_settings);
        foreach (var tvm in MovieTokens)
            tvm.NotifyBlacklistChanged();

        StatusMessage = $"Removed \"{entry}\" from blacklist.";
    }

    [RelayCommand]
    private void ToggleToken(TokenViewModel? token)
    {
        if (token is null) return;
        token.IsExcluded = !token.IsExcluded;
        if (ShowMoviePanel || ShowSeriesPanel)
            RefreshMoviePreview();
        else if (ShowSeasonPanel)
            SyncSeasonFromMovieTokens();
    }

    private void SyncSeasonFromMovieTokens()
    {
        var refTokens = MovieTokens.Select(t => t.Model);
        foreach (var row in EpisodeRows)
        {
            row.ApplyExcludeFromReference(refTokens);
            row.RefreshPreview(ShowName);
        }
    }

    private void LoadSeason(string seasonPath)
    {
        MovieTokens.Clear();
        EpisodeRows.Clear();

        var files = Directory.GetFiles(seasonPath)
            .Where(f => MediaItemDetector.IsVideoFile(f, _settings)
                && TvNamingBuilder.TryParseEpisodeCode(Path.GetFileName(f)) is not null)
            .OrderBy(f => f)
            .ToList();

        if (files.Count == 0)
        {
            StatusMessage = "No episode files found in this season folder.";
            return;
        }

        var firstStem = Path.GetFileNameWithoutExtension(files[0]);
        ShowName = TvNamingBuilder.InferShowNameFromFileName(firstStem);
        var refTokens = FilenameTokenizer.Tokenize(firstStem);
        TokenBlacklist.Apply(refTokens, _settings.TokenBlacklist);
        foreach (var t in refTokens)
            MovieTokens.Add(CreateTokenViewModel(t));

        foreach (var file in files)
        {
            var stem = Path.GetFileNameWithoutExtension(file);
            var tokens = FilenameTokenizer.Tokenize(stem);
            TokenBlacklist.Apply(tokens, _settings.TokenBlacklist);
            var row = new EpisodeRowViewModel(file, tokens);
            var inferredTitle = TvNamingBuilder.TryInferEpisodeTitle(file);
            if (!string.IsNullOrWhiteSpace(inferredTitle))
                row.EpisodeTitle = inferredTitle;
            row.SetShowName(ShowName);
            EpisodeRows.Add(row);
        }

        SeasonFolderName = TvNamingBuilder.SuggestSeasonFolderName(Path.GetFileName(seasonPath), ShowName);
        LoadNasDestinations(seasonPath);
        StatusMessage = $"Season: {EpisodeRows.Count} episodes";
    }

    partial void OnShowNameChanged(string value)
    {
        foreach (var row in EpisodeRows)
            row.SetShowName(value);

        if (!ShowSeasonPanel || string.IsNullOrWhiteSpace(value))
            return;

        var seasonNumber = TvNamingBuilder.TryParseSeasonNumber(SeasonFolderName)
            ?? (_selectedFolderPath is not null
                ? TvNamingBuilder.TryParseSeasonNumber(Path.GetFileName(_selectedFolderPath))
                : null);
        if (seasonNumber is not null)
            SeasonFolderName = TvNamingBuilder.BuildSeasonFolderName(value, seasonNumber.Value);
    }

    [RelayCommand]
    private void ApplyMovie()
    {
        if (ShowSeriesPanel)
            ApplyShowFolderInternal(advanceToNext: true);
        else
            ApplyMovieInternal(advanceToNext: true);
    }

    [RelayCommand]
    private void ApplyAndAdvance()
    {
        if (ShowMoviePanel)
            ApplyMovieInternal(advanceToNext: true);
        else if (ShowSeriesPanel)
            ApplyShowFolderInternal(advanceToNext: true);
        else if (ShowSeasonPanel)
            ApplySeason();
    }

    [RelayCommand]
    private void SelectAdjacentMediaFolder(int direction) => NavigateToAdjacentMediaFolder(direction);

    [RelayCommand]
    private void ToggleFocusedToken()
    {
        if (FocusedTokenIndex < 0 || FocusedTokenIndex >= MovieTokens.Count)
            return;

        ToggleToken(MovieTokens[FocusedTokenIndex]);
    }

    [RelayCommand]
    private void ToggleTokenByIndex(int index)
    {
        if (index < 0 || index >= MovieTokens.Count)
            return;

        FocusedTokenIndex = index;
        UpdateTokenFocusHighlight();
        ToggleToken(MovieTokens[index]);
    }

    [RelayCommand]
    private void MoveTokenFocus(int delta)
    {
        if (MovieTokens.Count == 0)
            return;

        if (FocusedTokenIndex < 0)
            FocusedTokenIndex = 0;
        else
            FocusedTokenIndex = Math.Clamp(FocusedTokenIndex + delta, 0, MovieTokens.Count - 1);

        UpdateTokenFocusHighlight();
    }

    [RelayCommand]
    private void BlacklistFocusedToken()
    {
        if (FocusedTokenIndex < 0 || FocusedTokenIndex >= MovieTokens.Count)
            return;

        var token = MovieTokens[FocusedTokenIndex];
        if (token.IsOnBlacklist)
            RemoveTokenFromBlacklist(token);
        else
            AddTokenToBlacklist(token);
    }

    [RelayCommand]
    private void FocusPreviewName() => RequestFocusPreviewName?.Invoke();

    private void ApplyMovieInternal(bool advanceToNext)
    {
        if (_selectedFolderPath is null || !ShowMoviePanel)
            return;

        if (MissingYearWarning)
        {
            var warn = MessageBox.Show(
                "Year is missing. Apply anyway?",
                "Missing year",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (warn != MessageBoxResult.Yes)
                return;
        }

        var baseName = PathSanitizer.SanitizeFileName(PreviewName.Trim());
        if (string.IsNullOrWhiteSpace(baseName))
        {
            MessageBox.Show("Suggested name cannot be empty.", "Rename", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var oldPath = _selectedFolderPath;
        var result = _renameService.ApplyMovieRename(oldPath, baseName, _settings);
        if (!result.Success)
        {
            MessageBox.Show(result.ErrorMessage, "Rename failed", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (result.Batch is not null)
            _undoService.Record(result.Batch);

        CanUndo = _undoService.CanUndo;
        PreviewName = baseName;

        var parent = Directory.GetParent(oldPath)?.FullName;
        if (parent is null)
            return;

        var newPath = Path.Combine(parent, baseName);
        MigrateStagingAfterRename(oldPath, newPath);
        StageFolderForCopy(newPath);
        RefreshParentAndSelect(newPath);

        if (!advanceToNext)
        {
            StatusMessage = $"Renamed to {baseName}";
            return;
        }

        var nextPath = FolderTreeNavigator.GetAdjacentMediaFolder(newPath, _settings, 1);
        if (nextPath is not null)
        {
            NavigateToMediaFolder(nextPath);
            StatusMessage = $"Renamed to {baseName} → next";
        }
        else
        {
            StatusMessage = $"Renamed to {baseName} (last in folder)";
            RequestFocusTree?.Invoke();
        }
    }

    private void ApplyShowFolderInternal(bool advanceToNext)
    {
        if (_selectedFolderPath is null || !ShowSeriesPanel)
            return;

        if (MissingYearWarning)
        {
            var warn = MessageBox.Show(
                "Year is missing. Apply anyway?",
                "Missing year",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (warn != MessageBoxResult.Yes)
                return;
        }

        var baseName = PathSanitizer.SanitizeFileName(PreviewName.Trim());
        if (string.IsNullOrWhiteSpace(baseName))
        {
            MessageBox.Show("Suggested name cannot be empty.", "Rename", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var oldPath = _selectedFolderPath;
        var result = _renameService.ApplyShowFolderRename(oldPath, baseName);
        if (!result.Success)
        {
            MessageBox.Show(result.ErrorMessage, "Rename failed", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (result.Batch is not null)
            _undoService.Record(result.Batch);

        CanUndo = _undoService.CanUndo;
        PreviewName = baseName;

        var newPath = Path.Combine(Directory.GetParent(oldPath)!.FullName, baseName);
        MigrateStagingAfterRename(oldPath, newPath);
        StageFolderForCopy(newPath);
        RefreshParentAndSelect(newPath);

        if (!advanceToNext)
        {
            StatusMessage = $"Renamed series to {baseName}";
            return;
        }

        var nextPath = FolderTreeNavigator.GetAdjacentMediaFolder(newPath, _settings, 1);
        if (nextPath is not null)
        {
            NavigateToMediaFolder(nextPath);
            StatusMessage = $"Renamed to {baseName} → next";
        }
        else
        {
            StatusMessage = $"Renamed to {baseName} (last in folder)";
            RequestFocusTree?.Invoke();
        }
    }

    private void MigrateStagingAfterRename(string oldPath, string newPath)
    {
        var oldKey = NormalizeFolderKey(oldPath);
        var newKey = NormalizeFolderKey(newPath);
        if (_stagedCopyFolders.Remove(oldKey))
            _stagedCopyFolders.Add(newKey);

        if (_nasParentOverrides.Remove(oldKey, out var nasParent))
            _nasParentOverrides[newKey] = nasParent;

        UpdateStagedCopySummary();
    }

    private void NavigateToAdjacentMediaFolder(int direction)
    {
        if (_selectedFolderPath is null)
            return;

        var path = FolderTreeNavigator.GetAdjacentMediaFolder(_selectedFolderPath, _settings, direction);
        if (path is null)
        {
            StatusMessage = direction > 0 ? "Last item in folder." : "First item in folder.";
            return;
        }

        NavigateToMediaFolder(path);
    }

    private void NavigateToMediaFolder(string path)
    {
        var parentPath = Directory.GetParent(path)?.FullName;
        if (parentPath is not null)
        {
            _treeService.EnsurePathExpanded(GetActiveTreeRoots(), path, EnsureNodeLoaded);
            var parentNode = _treeService.FindNodeByPath(GetActiveTreeRoots(), parentPath);
            if (parentNode is not null)
            {
                parentNode.Children.Clear();
                parentNode.IsLoaded = false;
                LoadChildren(parentNode);
                parentNode.IsLoaded = true;
                parentNode.IsExpanded = true;
            }
        }

        var node = _treeService.FindNodeByPath(GetActiveTreeRoots(), path);
        if (node is not null)
            TreeNodeSelectRequested?.Invoke(node);

        _selectedFolderPath = path;
        SelectFolder(path);
        RequestFocusTree?.Invoke();
    }

    [RelayCommand]
    private void ApplySeason()
    {
        if (_selectedFolderPath is null || !ShowSeasonPanel) return;

        var newSeasonName = PathSanitizer.SanitizeFileName(SeasonFolderName.Trim());
        if (string.IsNullOrWhiteSpace(newSeasonName))
        {
            MessageBox.Show("Season folder name cannot be empty.", "Rename", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        newSeasonName = TvNamingBuilder.NormalizeSeasonFolderName(newSeasonName, ShowName);

        var lines = new List<string>
        {
            $"[folder] {Path.GetFileName(_selectedFolderPath)} → {newSeasonName}"
        };
        lines.AddRange(EpisodeRows.Select(r => $"{r.OriginalFileName} → {r.PreviewName}"));
        var msg = string.Join(Environment.NewLine, lines.Take(20));
        if (lines.Count > 20)
            msg += $"{Environment.NewLine}... and {lines.Count - 20} more";

        if (MessageBox.Show(msg, "Confirm season rename", MessageBoxButton.OKCancel) != MessageBoxResult.OK)
            return;

        var episodes = EpisodeRows
            .Select(r => new SeasonEpisodeRename(r.SourcePath, r.PreviewName))
            .ToList();

        var result = _renameService.ApplySeasonRename(_selectedFolderPath, newSeasonName, episodes, _settings);

        if (!result.Success)
        {
            MessageBox.Show(result.ErrorMessage, "Rename failed", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (result.Batch is not null)
            _undoService.Record(result.Batch);

        CanUndo = _undoService.CanUndo;
        StatusMessage = "Season renamed.";

        var parent = Directory.GetParent(_selectedFolderPath)?.FullName;
        if (parent is not null)
        {
            var oldPath = _selectedFolderPath;
            var newSeasonPath = Path.Combine(parent, newSeasonName);
            MigrateStagingAfterRename(oldPath, newSeasonPath);
            StageFolderForCopy(newSeasonPath);
            RefreshParentAndSelect(newSeasonPath);
        }
    }

    [RelayCommand]
    private void Undo()
    {
        var result = _undoService.Undo();
        CanUndo = _undoService.CanUndo;
        if (!result.Success)
            MessageBox.Show(result.ErrorMessage, "Undo failed", MessageBoxButton.OK, MessageBoxImage.Error);
        else
        {
            StatusMessage = "Undo completed.";
            if (_selectedFolderPath is not null)
                RefreshParentAndSelect(_selectedFolderPath);
        }
    }

    [RelayCommand]
    private async Task CopyToNasAsync()
    {
        if (!IsPcLibraryActive)
            return;

        if (_selectedFolderPath is null || !Directory.Exists(_selectedFolderPath))
        {
            MessageBox.Show("Select a folder to copy.", "Copy to NAS", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var candidates = ListCopyCandidates(_selectedFolderPath);
        if (candidates.Count == 0)
        {
            MessageBox.Show(
                "No movie or season folders found to copy. Select the Movies/Series root or a media folder.",
                "Copy to NAS", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!TryPickFoldersToCopy(candidates, out var folders))
            return;

        var refreshRoot = GetTransferRefreshRoot(folders);
        _transferCts = new CancellationTokenSource();
        ShowTransferProgress = true;
        CanCancelTransfer = true;
        IsTransferIndeterminate = false;
        TransferPercent = 0;
        TransferJobPercent = 0;
        TransferCurrentItem = string.Empty;
        TransferSpeedLabel = "— MB/s";

        var progress = new Progress<TransferProgressInfo>(UpdateTransferProgress);
        TransferSummary summary;
        var cancelled = false;
        try
        {
            var token = _transferCts.Token;
            var nasOverrides = BuildNasOverridesForFolders(folders);
            summary = await Task.Run(
                () => _transferService.CopyFoldersToNasAsync(
                    folders, _settings, progress, token, nasOverrides),
                token);
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
            summary = new TransferSummary { Items = [] };
            StatusMessage = "Transfer cancelled.";
            TransferPhaseLabel = "Cancelled";
            TransferMessage = "Transfer stopped.";
        }
        catch (Exception ex)
        {
            summary = new TransferSummary
            {
                Items =
                [
                    new TransferItemResult(
                        _selectedFolderPath ?? string.Empty,
                        string.Empty,
                        false,
                        $"Unexpected transfer error: {ex.Message}")
                ]
            };
            StatusMessage = "Transfer failed.";
            TransferPhaseLabel = "Failed";
            TransferMessage = ex.Message;
        }
        finally
        {
            _transferCts?.Dispose();
            _transferCts = null;
            CanCancelTransfer = false;
            ShowTransferProgress = false;
        }

        if (cancelled)
            return;

        var msg = summary.FormatSummaryMessage();
        StatusMessage = msg;

        if (summary.FailureCount > 0)
        {
            var errors = string.Join(Environment.NewLine,
                summary.Items.Where(i => !i.Success).Select(i => $"{Path.GetFileName(i.SourcePath)}: {i.Error}"));
            MessageBox.Show(msg + Environment.NewLine + Environment.NewLine + errors, "Transfer complete",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        else if (summary.Items.Count > 0)
        {
            MessageBox.Show(msg, "Transfer complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        RemoveStagedFoldersAfterCopy(folders);
        RefreshAfterTransfer(folders, refreshRoot);
    }

    [RelayCommand(CanExecute = nameof(CanCancelTransfer))]
    private void CancelTransfer()
    {
        _transferCts?.Cancel();
        CanCancelTransfer = false;
    }

    private string? GetTransferRefreshRoot(IReadOnlyList<string> folders)
    {
        if (folders.Count == 0)
            return null;

        var first = folders[0];
        var moviesPc = NormalizePath(_settings.PcMoviesPath);
        var seriesPc = NormalizePath(_settings.PcSeriesPath);

        if (!string.IsNullOrEmpty(moviesPc)
            && first.StartsWith(moviesPc, StringComparison.OrdinalIgnoreCase)
            && folders.Count > 1)
            return moviesPc;

        if (!string.IsNullOrEmpty(seriesPc)
            && first.StartsWith(seriesPc, StringComparison.OrdinalIgnoreCase)
            && folders.Count > 1)
            return seriesPc;

        return Directory.GetParent(first)?.FullName;
    }

    private void RefreshAfterTransfer(IReadOnlyList<string> folders, string? refreshRoot)
    {
        if (refreshRoot is not null)
        {
            RefreshNodeChildren(refreshRoot);
            var rootNode = _treeService.FindNodeByPath(GetActiveTreeRoots(), refreshRoot);
            if (rootNode is not null)
                TreeNodeSelectRequested?.Invoke(rootNode);
        }
        else if (folders.Count > 0)
        {
            RefreshParentChildren(folders[0]);
        }

        if (folders.All(f => !Directory.Exists(f)))
        {
            ShowMoviePanel = false;
            ShowSeriesPanel = false;
            ShowFolderRenamePanel = false;
            ShowSeasonPanel = false;
            MovieTokens.Clear();
            EpisodeRows.Clear();
            _selectedFolderPath = refreshRoot;
            SelectedTreePath = refreshRoot;
        }
    }

    private static string NormalizePath(string path) =>
        string.IsNullOrWhiteSpace(path)
            ? string.Empty
            : Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

    private void UpdateTransferProgress(TransferProgressInfo info)
    {
        TransferPercent = Math.Clamp(info.OverallPercent, 0, 100);
        TransferJobPercent = Math.Clamp(info.JobPercent, 0, 100);
        TransferOverallLabel = info.OverallPercentLabel;
        TransferJobPercentLabel = info.JobPercentLabel;
        TransferMessage = info.Message;
        TransferCurrentItem = info.ItemLabel;
        TransferCurrentFile = info.CurrentFileName ?? string.Empty;
        TransferFilesLabel = info.FilesLabel;
        TransferBytesLabel = info.BytesLabel;
        TransferBatchBytesLabel = info.BatchBytesLabel;
        TransferSpeedLabel = info.SpeedLabel;
        TransferPhaseLabel = info.Phase switch
        {
            TransferPhase.Preparing => "Preparing",
            TransferPhase.Copying => "Copying",
            TransferPhase.Verifying => "Verifying",
            TransferPhase.CleaningUp => "Cleaning up",
            TransferPhase.Complete => "Complete",
            TransferPhase.Failed => "Failed",
            TransferPhase.Cancelled => "Cancelled",
            _ => string.Empty
        };
        IsTransferIndeterminate = info.Phase == TransferPhase.Preparing;
        StatusMessage = info.Message;
    }

    partial void OnCanCancelTransferChanged(bool value) => CancelTransferCommand.NotifyCanExecuteChanged();

    [RelayCommand]
    private void RefreshFolderTree()
    {
        ClearNasDestinationCache();
        foreach (var root in GetActiveTreeRoots())
            RefreshNodeAndExpandedDescendants(root);

        if (_selectedFolderPath is not null && Directory.Exists(_selectedFolderPath))
            SelectFolder(_selectedFolderPath);

        StatusMessage = "Folder tree refreshed.";
    }

    private void RefreshNodeAndExpandedDescendants(FolderTreeNodeViewModel node)
    {
        var expandedChildPaths = node.IsLoaded
            ? node.Children.Where(c => c.IsExpanded).Select(c => c.FullPath)
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];

        node.Children.Clear();
        node.IsLoaded = false;
        LoadChildren(node);
        node.IsLoaded = true;

        foreach (var child in node.Children)
        {
            if (!expandedChildPaths.Contains(child.FullPath))
                continue;

            child.IsExpanded = true;
            RefreshNodeAndExpandedDescendants(child);
        }
    }

    [RelayCommand]
    private void OpenSettings()
    {
        var dlg = new SettingsWindow(_settingsStore, _settings);
        if (dlg.ShowDialog() == true)
        {
            _settings = dlg.Settings;
            ClearNasDestinationCache();
            LoadSettingsAndTree();
            if (ShowMoviePanel && _selectedFolderPath is not null)
                LoadMovie(_selectedFolderPath);
            else if (ShowSeriesPanel && _selectedFolderPath is not null)
                LoadShowFolder(_selectedFolderPath);
            else if (ShowSeasonPanel && _selectedFolderPath is not null)
                LoadSeason(_selectedFolderPath);
        }
    }

    [RelayCommand]
    private void ExpandNode(FolderTreeNodeViewModel? node)
    {
        if (node is null || node.IsLoaded) return;
        LoadChildren(node);
        node.IsLoaded = true;
        node.IsExpanded = true;
    }

    public void LoadChildren(FolderTreeNodeViewModel node)
    {
        if (!Directory.Exists(node.FullPath)) return;

        try
        {
            node.Children.Clear();
            foreach (var dir in Directory.GetDirectories(node.FullPath).OrderBy(d => d))
            {
                var name = Path.GetFileName(dir);
                var kind = node.IsSyntheticRoot
                    ? MediaSelectionKind.None
                    : MediaItemDetector.ClassifyPath(dir, _settings);

                node.Children.Add(new FolderTreeNodeViewModel(name, dir, selectionKind:
                    kind == MediaSelectionKind.None ? null : kind));
            }
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }
}
