using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Lafm.Core.Activity;
using Lafm.Core.Media;
using Lafm.Core.Naming;
using Lafm.Core.Parsing;
using Lafm.Core.Rename;
using Lafm.Core.Settings;
using Lafm.App;
using Lafm.App.Services;
using Lafm.Core.State;
using Lafm.Core.Subtitles;
using Lafm.Core.Transfer;

namespace Lafm.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly SettingsStore _settingsStore = new();
    private readonly UndoService _undoService = new();
    private readonly RobocopyTransferService _transferService = new();
    private readonly FolderTreeService _treeService = new();
    private readonly AppStateStore _stateStore = new();
    private readonly ActivityLogService _activityLogService = new();
    private readonly NasComparisonService _nasComparisonService = new();
    private readonly MediaFolderHealthService _folderHealthService = new();
    private readonly MediaFolderReadinessService _folderReadinessService = new();
    private readonly FolderOperationService _folderOperationService = new();
    private readonly FolderFileService _folderFileService = new();
    private readonly SessionStateCoordinator _sessionCoordinator = new();
    private readonly RenameWorkflowCoordinator _renameCoordinator = new();
    private readonly SubtitleWorkflowCoordinator _subtitleCoordinator = new();
    private readonly FolderCleanupService _folderCleanupService = new();
    private readonly TransferWorkflowCoordinator _transferCoordinator;
    private readonly DispatcherTimer _scheduleTimer = new();

    private AppSettings _settings = new();
    private AppSessionState _sessionState = new();
    private string? _selectedFolderPath;
    private int? _folderSeasonNumber;
    private MediaSelectionKind _selectionKind;
    private bool _isPreviewNameManual;
    private string _manualPreviewTitle = string.Empty;
    private bool _suppressPreviewNameCallback;
    private bool _suppressNasDestinationCallback;
    private bool _suppressDocumentaryTreatmentCallback;

    private readonly HashSet<string> _stagedCopyFolders = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _nasParentOverrides = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IReadOnlyList<NasDestination>> _nasContainerFoldersByRoot = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _nasLoadCts;
    private CancellationTokenSource? _subtitleProbeCts;
    private int _treeHealthGeneration;
    private int _folderDetailLoadGeneration;
    private string? _lastPcSelectedPath;
    private string? _lastNasSelectedPath;
    private readonly Dictionary<string, int> _loadChildrenGenerations = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _selectedTreePaths = new(StringComparer.OrdinalIgnoreCase);

    private sealed record TreeChildEntry(
        string FullPath,
        string Name,
        MediaSelectionKind? SelectionKind,
        bool HasSubdirectories,
        bool IsLooseMovieFile = false);

    public ObservableCollection<FolderTreeNodeViewModel> PcTreeRoots { get; } = [];
    public ObservableCollection<FolderTreeNodeViewModel> NasTreeRoots { get; } = [];
    public ObservableCollection<TokenViewModel> MovieTokens { get; } = [];
    public ObservableCollection<EpisodeRowViewModel> EpisodeRows { get; } = [];
    public ObservableCollection<MovieFileRowViewModel> MovieFileRows { get; } = [];
    public ObservableCollection<NasDestination> NasDestinations { get; } = [];
    public ObservableCollection<FolderFileRowViewModel> FolderFiles { get; } = [];
    public ObservableCollection<FolderFileExtensionGroupViewModel> FolderFileExtensions { get; } = [];

    [ObservableProperty]
    private string _previewName = string.Empty;

    [ObservableProperty]
    private string _statusMessage = "Configure paths in Settings to begin.";

    [ObservableProperty]
    private string? _yearOverride;

    [ObservableProperty]
    private bool _missingYearWarning;

    [ObservableProperty]
    private bool _missingSubtitlesWarning;

    [ObservableProperty]
    private bool _missingSubtitlesIgnored;

    [ObservableProperty]
    private bool _misplacedSubtitlesWarning;

    [ObservableProperty]
    private bool _showMoviePanel;

    [ObservableProperty]
    private bool _showSeasonPanel;

    [ObservableProperty]
    private bool _showCollectionPanel;

    [ObservableProperty]
    private bool _showSeriesPanel;

    [ObservableProperty]
    private bool _showFolderRenamePanel;

    [ObservableProperty]
    private bool _showBookRenamePanel;

    [ObservableProperty]
    private bool _showContainerCleanupPanel;

    [ObservableProperty]
    private bool _showFolderFilesPanel;

    [ObservableProperty]
    private bool _showDocumentaryTreatmentSwitch;

    [ObservableProperty]
    private DocumentaryFolderTreatment _selectedDocumentaryTreatment;

    [ObservableProperty]
    private bool _showBusyFolderPanel;

    [ObservableProperty]
    private string _busyFolderMessage = string.Empty;

    public DocumentaryFolderTreatment[] DocumentaryTreatmentOptions { get; } =
    [
        DocumentaryFolderTreatment.Auto,
        DocumentaryFolderTreatment.Movie,
        DocumentaryFolderTreatment.Series
    ];

    [ObservableProperty]
    private int _folderFileCount;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteFilesByExtensionCommand))]
    private bool _canDeleteFolderFiles;

    [ObservableProperty]
    private string _folderFilesSummary = string.Empty;

    [ObservableProperty]
    private string _showName = string.Empty;

    [ObservableProperty]
    private string _seasonFolderName = string.Empty;

    [ObservableProperty]
    private string _collectionFolderName = string.Empty;

    [ObservableProperty]
    private bool _moveMoviesToOwnFolders;

    [ObservableProperty]
    private MovieFileRowViewModel? _selectedCollectionRow;

    [ObservableProperty]
    private string _collectionMovieStatus = string.Empty;

    [ObservableProperty]
    private string? _selectedTreePath;

    [ObservableProperty]
    private int _selectedTreeCount;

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

    [ObservableProperty]
    private bool _isTransferPaused;

    [ObservableProperty]
    private string _treeSearchText = string.Empty;

    [ObservableProperty]
    private string _scheduledCopySummary = string.Empty;

    [ObservableProperty]
    private string _renameQueueSummary = string.Empty;

    private CancellationTokenSource? _transferCts;
    private bool _downloadSubtitlesAfterRename;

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

    public IReadOnlyCollection<string> SelectedTreePaths => _selectedTreePaths;

    public event Action<FolderTreeNodeViewModel>? TreeNodeSelectRequested;
    public event Action? RequestFocusTree;
    public event Action? RequestFocusPreviewName;
    public event Action? CommitPendingEdits;

    public MainViewModel()
    {
        _transferCoordinator = new TransferWorkflowCoordinator(_transferService);
        _sessionState = _stateStore.Load();
        RestoreSessionState();
        _activityLogService.MigrateFromCopyHistoryIfNeeded(_sessionState.CopyHistory);
        LoadSettingsAndTree();
        _scheduleTimer.Interval = TimeSpan.FromSeconds(30);
        _scheduleTimer.Tick += async (_, _) => await RunScheduledCopyIfDueAsync();
        _scheduleTimer.Start();
        _ = RestoreLastSelectionAsync();
    }

    private async Task RestoreLastSelectionAsync()
    {
        var path = IsPcLibraryActive ? _lastPcSelectedPath : _lastNasSelectedPath;
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            return;

        await NavigateToMediaFolderAsync(path).ConfigureAwait(true);
    }

    private void RestoreSessionState()
    {
        _sessionCoordinator.Restore(
            _sessionState,
            _stagedCopyFolders,
            _nasParentOverrides,
            _undoService,
            UpdateStagedCopySummary,
            summary => ScheduledCopySummary = summary,
            summary => RenameQueueSummary = summary,
            path => _lastPcSelectedPath = path,
            path => _lastNasSelectedPath = path);
        CanUndo = _undoService.CanUndo;
        CancelStaleTransferQueueItems();
    }

    private void CancelStaleTransferQueueItems()
    {
        var changed = false;
        foreach (var item in _sessionState.TransferQueue)
        {
            if (item.Status != QueueItemStatus.Running)
                continue;

            item.Status = QueueItemStatus.Cancelled;
            changed = true;
        }

        if (changed)
            SaveSessionState();
    }

    public void ShutdownTransfers()
    {
        _scheduleTimer.Stop();

        var transferInProgress = ShowTransferProgress || _transferCts is not null;

        try { _transferCts?.Cancel(); }
        catch (ObjectDisposedException) { }

        _transferService.KillActiveTransfer();

        var changed = false;
        foreach (var item in _sessionState.TransferQueue)
        {
            if (transferInProgress)
            {
                if (item.Status is QueueItemStatus.Completed or QueueItemStatus.Failed or QueueItemStatus.Cancelled)
                    continue;

                item.Status = QueueItemStatus.Cancelled;
                changed = true;
            }
            else if (item.Status == QueueItemStatus.Running)
            {
                item.Status = QueueItemStatus.Cancelled;
                changed = true;
            }
        }

        if (changed || transferInProgress)
            SaveSessionState();
    }

    private void SaveSessionState()
    {
        _sessionCoordinator.Save(
            _sessionState,
            _stagedCopyFolders,
            _nasParentOverrides,
            _lastPcSelectedPath,
            _lastNasSelectedPath,
            _undoService,
            _sessionState.ScheduledCopyAtLocal,
            _stateStore);
        UpdateRenameQueueSummary();
    }

    private void UpdateRenameQueueSummary()
    {
        var pending = _sessionState.RenameQueue.Count(q => q.Status == QueueItemStatus.Pending);
        RenameQueueSummary = pending > 0 ? $"Rename queue: {pending} pending" : string.Empty;
    }

    private void LogActivity(
        ActivityCategory category,
        ActivityLevel level,
        string message,
        string? detail = null,
        string? path = null,
        bool updateStatus = true)
    {
        _activityLogService.Append(new ActivityLogEntry
        {
            Timestamp = DateTime.UtcNow,
            Category = category,
            Level = level,
            Message = message,
            Detail = detail,
            Path = path
        });

        if (updateStatus)
            StatusMessage = message;
    }

    private void LoadSettingsAndTree()
    {
        _settings = _settingsStore.Load();
        BuildTreeRoots(PcTreeRoots, _settings.PcMoviesPath, _settings.PcDocumentariesPath, _settings.PcSeriesPath, _settings.PcBooksPath);
        BuildTreeRoots(NasTreeRoots, _settings.NasMoviesPath, _settings.NasDocumentariesPath, _settings.NasShowsPath, _settings.NasBooksPath);
        UpdateStatusForActiveLibrary();
    }

    private static void BuildTreeRoots(
        ObservableCollection<FolderTreeNodeViewModel> roots,
        string moviesPath,
        string documentariesPath,
        string seriesPath,
        string booksPath)
    {
        roots.Clear();

        if (!string.IsNullOrWhiteSpace(moviesPath))
            roots.Add(new FolderTreeNodeViewModel("Movies", moviesPath, true));

        if (!string.IsNullOrWhiteSpace(documentariesPath))
            roots.Add(new FolderTreeNodeViewModel("Documentaries", documentariesPath, true));

        if (!string.IsNullOrWhiteSpace(seriesPath))
            roots.Add(new FolderTreeNodeViewModel("Series", seriesPath, true));

        if (!string.IsNullOrWhiteSpace(booksPath))
            roots.Add(new FolderTreeNodeViewModel("Books", booksPath, true));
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
                ? "Set PC Movies, Documentaries, Series, and Books paths in Settings."
                : "Set NAS Movies, Documentaries, Shows, and Books paths in Settings.";
            return;
        }

        StatusMessage = "Keyboard: Ctrl+Enter apply & next · ↑/↓ prev/next folder · Space toggle token · 1-9 token · B blacklist · Ctrl+Z undo · F1 shortcuts";
    }

    partial void OnActiveLibrarySourceChanged(MediaLibrarySource value)
    {
        ClearTreeMultiSelection();
        _treeHealthGeneration++;
        OnPropertyChanged(nameof(IsPcLibraryActive));
        OnPropertyChanged(nameof(ShowStagedCopyUi));
        UpdateStatusForActiveLibrary();

        var path = value == MediaLibrarySource.Pc ? _lastPcSelectedPath : _lastNasSelectedPath;
        if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
            _ = NavigateToMediaFolderAsync(path);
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
        ShowCollectionPanel = false;
        ShowContainerCleanupPanel = false;
        ShowFolderRenamePanel = false;
        ShowBookRenamePanel = false;
        ShowFolderFilesPanel = false;
        ShowDocumentaryTreatmentSwitch = false;
        ShowBusyFolderPanel = false;
        BusyFolderMessage = string.Empty;
        FolderFiles.Clear();
        FolderFileExtensions.Clear();
        FolderFileCount = 0;
        FolderFilesSummary = string.Empty;
        CanDeleteFolderFiles = false;
        MovieTokens.Clear();
        EpisodeRows.Clear();
        MovieFileRows.Clear();
        SelectedCollectionRow = null;
        CollectionMovieStatus = string.Empty;
        PreviewName = string.Empty;
    }

    private void UpdateDocumentaryTreatmentUi(string path)
    {
        var topLevel = MediaItemDetector.GetDocumentaryTopLevelFolder(path, _settings);
        ShowDocumentaryTreatmentSwitch = topLevel is not null;
        if (topLevel is null)
            return;

        _suppressDocumentaryTreatmentCallback = true;
        SelectedDocumentaryTreatment = MediaItemDetector.GetDocumentaryFolderTreatment(path, _settings);
        _suppressDocumentaryTreatmentCallback = false;
    }

    partial void OnSelectedDocumentaryTreatmentChanged(DocumentaryFolderTreatment value)
    {
        if (_suppressDocumentaryTreatmentCallback || _selectedFolderPath is null)
            return;

        if (!MediaItemDetector.IsUnderDocumentariesRoot(_selectedFolderPath, _settings))
            return;

        var previous = MediaItemDetector.GetDocumentaryFolderTreatment(_selectedFolderPath, _settings);
        if (previous == value)
            return;

        MediaItemDetector.SetDocumentaryFolderTreatment(_selectedFolderPath, value, _settings);
        _settingsStore.Save(_settings);

        var topLevel = MediaItemDetector.GetDocumentaryTopLevelFolder(_selectedFolderPath, _settings);
        if (topLevel is not null)
        {
            var parent = Directory.GetParent(topLevel)?.FullName;
            if (!string.IsNullOrEmpty(parent))
                RefreshNodeChildren(parent);
            else
                RefreshNodeChildren(topLevel);
        }

        _ = NavigateToMediaFolderAsync(_selectedFolderPath);
        StatusMessage = value switch
        {
            DocumentaryFolderTreatment.Movie => "Treating this documentary folder as a movie.",
            DocumentaryFolderTreatment.Series => "Treating this documentary folder as a series.",
            _ => "Documentary folder treatment set to auto-detect."
        };
    }

    partial void OnSelectedCollectionRowChanged(MovieFileRowViewModel? value)
    {
        if (!ShowCollectionPanel)
            return;

        if (value is null)
        {
            MovieTokens.Clear();
            CollectionMovieStatus = string.Empty;
            return;
        }

        LoadCollectionRowTokens(value);
        UpdateCollectionMovieStatus();
    }

    partial void OnTreeSearchTextChanged(string value) => _ = ReloadTreeSearchAsync();

    public FolderTreeNodeViewModel? FindTreeNodeByPath(string path) =>
        _treeService.FindNodeByPath(GetActiveTreeRoots(), path);

    public void SetTreeSelection(string primaryPath, IReadOnlyList<string> paths)
    {
        var newPaths = paths
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var path in _selectedTreePaths)
        {
            if (newPaths.Contains(path, StringComparer.OrdinalIgnoreCase))
                continue;

            var node = FindTreeNodeByPath(path);
            if (node is not null)
                node.IsMultiSelected = false;
        }

        _selectedTreePaths.Clear();
        foreach (var path in newPaths)
            _selectedTreePaths.Add(path);

        foreach (var path in _selectedTreePaths)
        {
            var node = FindTreeNodeByPath(path);
            if (node is not null)
                node.IsMultiSelected = true;
        }

        SelectedTreeCount = _selectedTreePaths.Count;

        if (!string.Equals(SelectedTreePath, primaryPath, StringComparison.OrdinalIgnoreCase))
            SelectedTreePath = primaryPath;
    }

    public void ToggleTreeSelection(string path, string primaryPath)
    {
        if (_selectedTreePaths.Contains(path))
        {
            _selectedTreePaths.Remove(path);
            var node = FindTreeNodeByPath(path);
            if (node is not null)
                node.IsMultiSelected = false;
        }
        else
        {
            _selectedTreePaths.Add(path);
            var node = FindTreeNodeByPath(path);
            if (node is not null)
                node.IsMultiSelected = true;
        }

        SelectedTreeCount = _selectedTreePaths.Count;

        if (_selectedTreePaths.Count == 0)
        {
            if (SelectedTreePath is not null)
                ClearDetailPanel();
            return;
        }

        if (!string.Equals(SelectedTreePath, primaryPath, StringComparison.OrdinalIgnoreCase))
            SelectedTreePath = primaryPath;
    }

    public void ClearTreeMultiSelection()
    {
        foreach (var path in _selectedTreePaths)
        {
            var node = FindTreeNodeByPath(path);
            if (node is not null)
                node.IsMultiSelected = false;
        }

        _selectedTreePaths.Clear();
        SelectedTreeCount = 0;
    }

    public void ClearTreeSelection()
    {
        ClearTreeMultiSelection();
        ClearDetailPanel();
    }

    private async Task ReloadTreeSearchAsync()
    {
        var retainPrimary = SelectedTreePath;
        foreach (var root in GetActiveTreeRoots())
        {
            root.Children.Clear();
            root.IsLoaded = false;
            await LoadChildrenAsync(root).ConfigureAwait(true);
            root.IsExpanded = true;
        }

        if (!string.IsNullOrEmpty(retainPrimary)
            && FindTreeNodeByPath(retainPrimary) is not null)
        {
            SetTreeSelection(retainPrimary, [retainPrimary]);
        }
        else
        {
            ClearTreeMultiSelection();
        }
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
            _ = LoadChildrenAsync(node);
    }

    private Task EnsureNodeLoadedAsync(FolderTreeNodeViewModel node) =>
        node.IsLoaded ? Task.CompletedTask : LoadChildrenAsync(node);

    private void RefreshParentAndSelect(string newFolderPath) => _ = RefreshParentAndSelectAsync(newFolderPath);

    private async Task RefreshParentAndSelectAsync(string newFolderPath)
    {
        var parentPath = Directory.GetParent(newFolderPath)?.FullName;
        if (parentPath is null)
        {
            SelectFolder(newFolderPath);
            return;
        }

        await _treeService.EnsurePathExpandedAsync(GetActiveTreeRoots(), parentPath, EnsureNodeLoadedAsync)
            .ConfigureAwait(true);
        var parentNode = _treeService.FindNodeByPath(GetActiveTreeRoots(), parentPath);
        if (parentNode is null)
        {
            SelectFolder(newFolderPath);
            return;
        }

        parentNode.Children.Clear();
        parentNode.IsLoaded = false;
        await LoadChildrenAsync(parentNode).ConfigureAwait(true);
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
        _ = LoadChildrenAndExpandAsync(node);
    }

    private async Task LoadChildrenAndExpandAsync(FolderTreeNodeViewModel node)
    {
        await LoadChildrenAsync(node).ConfigureAwait(true);
        node.IsExpanded = true;
    }

    private void SelectFolder(string path) => _ = SelectFolderAsync(path);

    private async Task SelectFolderAsync(string path)
    {
        var generation = ++_folderDetailLoadGeneration;

        if (MediaItemDetector.IsLooseMovieFile(path, _settings))
        {
            _selectedFolderPath = path;
            if (IsPcLibraryActive)
                _lastPcSelectedPath = path;
            else
                _lastNasSelectedPath = path;
            SaveSessionState();

            ClearDetailContent();
            StatusMessage = $"Loose movie — right-click to move into its own folder: {Path.GetFileName(path)}";
            return;
        }

        _selectedFolderPath = path;
        if (IsPcLibraryActive)
            _lastPcSelectedPath = path;
        else
            _lastNasSelectedPath = path;
        SaveSessionState();

        var treeNode = FindTreeNodeByPath(path);
        MediaSelectionKind kind;
        var isCollection = false;
        var isContainer = false;
        var underDocumentaries = MediaItemDetector.IsUnderDocumentariesRoot(path, _settings);

        // Documentaries is hybrid and supports per-folder treatment overrides — always reclassify.
        if (!underDocumentaries
            && treeNode?.SelectionKind is MediaSelectionKind cachedKind
            && cachedKind != MediaSelectionKind.None)
        {
            kind = cachedKind;
            if (kind == MediaSelectionKind.MovieFolder)
            {
                isCollection = await Task.Run(() =>
                    MediaItemDetector.IsMovieCollectionFolder(path, _settings)).ConfigureAwait(true);
                if (generation != _folderDetailLoadGeneration)
                    return;
            }
        }
        else
        {
            var classified = await Task.Run(() =>
            {
                var detected = MediaItemDetector.ClassifyPath(path, _settings);
                var collection = detected == MediaSelectionKind.MovieFolder
                    && MediaItemDetector.IsMovieCollectionFolder(path, _settings);
                var container = detected == MediaSelectionKind.None
                    && MediaItemDetector.IsMovieContainerFolder(path, _settings);
                return (detected, collection, container);
            }).ConfigureAwait(true);

            if (generation != _folderDetailLoadGeneration)
                return;

            kind = classified.detected;
            isCollection = classified.collection;
            isContainer = classified.container;
        }

        if (!isContainer && kind == MediaSelectionKind.None)
        {
            isContainer = await Task.Run(() =>
                MediaItemDetector.IsMovieContainerFolder(path, _settings)).ConfigureAwait(true);
            if (generation != _folderDetailLoadGeneration)
                return;
        }

        _selectionKind = kind;

        var readiness = await Task.Run(() =>
            _folderReadinessService.Probe(path, _settings)).ConfigureAwait(true);
        if (generation != _folderDetailLoadGeneration)
            return;

        UpdateTreeNodeBusyStatus(path, readiness);

        if (readiness.IsBusy)
        {
            ShowMoviePanel = false;
            ShowCollectionPanel = false;
            ShowContainerCleanupPanel = false;
            ShowSeriesPanel = false;
            ShowSeasonPanel = false;
            ShowFolderRenamePanel = false;
            ShowBookRenamePanel = false;
            ShowBusyFolderPanel = true;
            BusyFolderMessage = readiness.Message;
            ClearDetailContent();
            UpdateDocumentaryTreatmentUi(path);
            StatusMessage = readiness.Message;

            ShowFolderFilesPanel = true;
            await LoadFolderFilesAsync(path, generation).ConfigureAwait(true);
            return;
        }

        ShowBusyFolderPanel = false;
        BusyFolderMessage = string.Empty;

        var isBookFolder = IsBookCopyFolder(path, _settings);
        ShowMoviePanel = kind == MediaSelectionKind.MovieFolder && !isCollection;
        ShowCollectionPanel = isCollection;
        ShowContainerCleanupPanel = isContainer && !isCollection;
        ShowSeriesPanel = kind == MediaSelectionKind.ShowFolder;
        ShowSeasonPanel = kind == MediaSelectionKind.SeasonFolder;
        ShowBookRenamePanel = isBookFolder;
        ShowFolderRenamePanel = ShowMoviePanel || ShowSeriesPanel || ShowContainerCleanupPanel;
        UpdateDocumentaryTreatmentUi(path);

        if (ShowCollectionPanel)
            await LoadMovieCollectionAsync(path, generation).ConfigureAwait(true);
        else if (ShowMoviePanel)
            await LoadMovieAsync(path, generation).ConfigureAwait(true);
        else if (ShowSeriesPanel)
            LoadShowFolder(path);
        else if (ShowSeasonPanel)
            await LoadSeasonAsync(path, generation).ConfigureAwait(true);
        else if (ShowContainerCleanupPanel)
            LoadContainerFolder(path);
        else if (ShowBookRenamePanel)
            LoadBookFolder(path);
        else
            ClearDetailContent();

        if (generation != _folderDetailLoadGeneration)
            return;

        if (kind != MediaSelectionKind.None || IsBookCopyFolder(path, _settings))
        {
            ShowFolderFilesPanel = true;
            await LoadFolderFilesAsync(path, generation).ConfigureAwait(true);
        }
        else
        {
            ShowFolderFilesPanel = false;
            FolderFiles.Clear();
            FolderFileExtensions.Clear();
            FolderFileCount = 0;
            FolderFilesSummary = string.Empty;
            CanDeleteFolderFiles = false;
        }

        if (generation != _folderDetailLoadGeneration)
            return;

        RefreshSelectedNodeQuality();
    }

    [RelayCommand]
    private void RecheckBusyFolder()
    {
        if (_selectedFolderPath is null)
            return;

        _ = NavigateToMediaFolderAsync(_selectedFolderPath);
    }

    private void UpdateTreeNodeBusyStatus(string path, MediaFolderReadinessResult readiness)
    {
        var node = FindTreeNodeByPath(path);
        if (node is null)
            return;

        node.SetDownloadBusy(readiness.IsBusy, readiness.Message);
    }

    private async Task LoadFolderFilesAsync(string folderPath, int generation)
    {
        try
        {
            var listing = await Task.Run(() => _folderFileService.ListFiles(folderPath)).ConfigureAwait(true);
            if (generation != _folderDetailLoadGeneration)
                return;

            FolderFiles.Clear();
            FolderFileExtensions.Clear();
            foreach (var entry in listing.Files)
                FolderFiles.Add(new FolderFileRowViewModel(entry));
            foreach (var group in listing.ExtensionGroups)
                FolderFileExtensions.Add(new FolderFileExtensionGroupViewModel(group.Extension, group.Count));

            FolderFileCount = listing.Files.Count;
            CanDeleteFolderFiles = _folderFileService.CanDeleteFiles(folderPath, _settings);
            FolderFilesSummary = listing.Files.Count == 0
                ? "No files in this folder."
                : $"{listing.Files.Count} file(s) · {listing.ExtensionGroups.Count} type(s)";
        }
        catch (Exception ex)
        {
            FolderFiles.Clear();
            FolderFileExtensions.Clear();
            FolderFileCount = 0;
            FolderFilesSummary = ex.Message;
            CanDeleteFolderFiles = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanDeleteFolderFiles))]
    private async Task DeleteFilesByExtensionAsync(string? extension)
    {
        if (string.IsNullOrWhiteSpace(extension) || _selectedFolderPath is null)
            return;

        var plan = _folderFileService.PlanDeleteByExtension(_selectedFolderPath, extension, _settings);
        if (!plan.IsValid)
        {
            MessageBox.Show(plan.ErrorMessage, "Delete files", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var folderName = Path.GetFileName(_selectedFolderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var message = $"{plan.WarningMessage}\n\nFolder: {folderName}";
        if (MessageBox.Show(message, "Delete files", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        var result = _folderFileService.ExecuteDelete(plan);
        if (!result.Success)
        {
            MessageBox.Show(result.ErrorMessage, "Delete files", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
            MessageBox.Show(result.ErrorMessage, "Delete files", MessageBoxButton.OK, MessageBoxImage.Warning);

        var generation = _folderDetailLoadGeneration;
        await LoadFolderFilesAsync(_selectedFolderPath, generation).ConfigureAwait(true);

        if (IsVideoExtension(extension))
            await ReloadCurrentFolderDetailAsync().ConfigureAwait(true);

        StatusMessage = $"Deleted {result.DeletedCount} {plan.Extension} file(s)";
        LogActivity(
            ActivityCategory.Folder,
            ActivityLevel.Info,
            $"Deleted {result.DeletedCount} {plan.Extension} file(s)",
            path: _selectedFolderPath,
            updateStatus: false);
    }

    private bool IsVideoExtension(string extension)
    {
        var normalized = extension.StartsWith('.') ? extension : "." + extension;
        return _settings.VideoExtensions.Contains(normalized, StringComparer.OrdinalIgnoreCase);
    }

    private async Task ReloadCurrentFolderDetailAsync()
    {
        if (_selectedFolderPath is null)
            return;

        var generation = ++_folderDetailLoadGeneration;
        if (ShowCollectionPanel)
            await LoadMovieCollectionAsync(_selectedFolderPath, generation).ConfigureAwait(true);
        else if (ShowMoviePanel)
            await LoadMovieAsync(_selectedFolderPath, generation).ConfigureAwait(true);
        else if (ShowSeasonPanel)
            await LoadSeasonAsync(_selectedFolderPath, generation).ConfigureAwait(true);

        if (generation != _folderDetailLoadGeneration)
            return;

        await LoadFolderFilesAsync(_selectedFolderPath, generation).ConfigureAwait(true);
    }

    private void ClearDetailContent()
    {
        MovieTokens.Clear();
        EpisodeRows.Clear();
        MovieFileRows.Clear();
        PreviewName = string.Empty;
    }

    private void RefreshSelectedNodeQuality()
    {
        if (ShowTransferProgress || _selectedFolderPath is null || !IsPcLibraryActive)
            return;

        var node = _treeService.FindNodeByPath(GetActiveTreeRoots(), _selectedFolderPath);
        if (node is not null)
            ApplyFolderQualityStatus(node);
    }

    private void LoadShowFolder(string folderPath)
    {
        LoadFolderNameTokens(folderPath, $"Series: {Path.GetFileName(folderPath)}");
    }

    private void LoadContainerFolder(string folderPath)
    {
        LoadFolderNameTokens(
            folderPath,
            $"Collection container — rename folder or use Clean up folder: {Path.GetFileName(folderPath)}");
    }

    private void LoadBookFolder(string folderPath)
    {
        MovieTokens.Clear();
        EpisodeRows.Clear();
        MovieFileRows.Clear();
        LoadNasDestinations(folderPath);

        _suppressPreviewNameCallback = true;
        _isPreviewNameManual = true;
        _manualPreviewTitle = Path.GetFileName(folderPath);
        PreviewName = _manualPreviewTitle;
        _suppressPreviewNameCallback = false;

        YearOverride = string.Empty;
        MissingYearWarning = false;
        MissingSubtitlesWarning = false;
        MisplacedSubtitlesWarning = false;
        MissingSubtitlesIgnored = false;
        StatusMessage = $"Book folder: {Path.GetFileName(folderPath)} — edit the name and apply, or F2 / right-click Rename in the tree.";
    }

    private void LoadFolderNameTokens(string folderPath, string statusMessage)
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
        _manualPreviewTitle = string.Empty;
        RefreshMoviePreview();
        ResetTokenFocus();
        MissingSubtitlesWarning = false;
        MisplacedSubtitlesWarning = false;
        MissingSubtitlesIgnored = SubtitleIgnoreService.IsPathIgnored(folderPath, _settings);
        StatusMessage = statusMessage;
    }

    private async Task LoadMovieAsync(string folderPath, int generation)
    {
        MovieTokens.Clear();
        EpisodeRows.Clear();
        StatusMessage = "Loading…";

        MovieLoadSnapshot? snapshot;
        try
        {
            snapshot = await Task.Run(() => BuildMovieLoadSnapshot(folderPath, _settings)).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            return;
        }

        if (generation != _folderDetailLoadGeneration || snapshot is null)
            return;

        if (snapshot.VideoPath is null)
        {
            StatusMessage = "No video file in this folder.";
            return;
        }

        foreach (var t in snapshot.Tokens)
            MovieTokens.Add(CreateTokenViewModel(t));

        YearOverride = snapshot.YearOverride;
        _isPreviewNameManual = false;
        _manualPreviewTitle = string.Empty;
        RefreshMoviePreview();
        ResetTokenFocus();
        LoadNasDestinations(folderPath);
        MissingSubtitlesWarning = false;
        MisplacedSubtitlesWarning = false;
        MissingSubtitlesIgnored = snapshot.MissingSubtitlesIgnored;
        QueueSubtitleProbe(snapshot.VideoPath, (has, misplaced) =>
        {
            MissingSubtitlesWarning = !has && !MissingSubtitlesIgnored;
            MisplacedSubtitlesWarning = misplaced;
        });
        StatusMessage = $"Movie: {Path.GetFileName(folderPath)}";
    }

    private sealed record MovieLoadSnapshot(
        string? VideoPath,
        List<Token> Tokens,
        string? YearOverride,
        bool MissingSubtitlesIgnored);

    private static MovieLoadSnapshot BuildMovieLoadSnapshot(string folderPath, AppSettings settings)
    {
        var video = MediaItemDetector.GetPrimaryVideoFile(folderPath, settings);
        if (video is null)
            return new MovieLoadSnapshot(null, [], null, false);

        var stem = MovieTokenSourceResolver.Resolve(folderPath, video);
        var tokens = FilenameTokenizer.Tokenize(stem);
        TokenBlacklist.Apply(tokens, settings.TokenBlacklist);
        return new MovieLoadSnapshot(
            video,
            tokens,
            FilenameTokenizer.GetYearFromTokens(tokens)?.ToString(),
            SubtitleIgnoreService.IsPathIgnored(folderPath, settings));
    }

    private async Task LoadMovieCollectionAsync(string folderPath, int generation)
    {
        MovieTokens.Clear();
        EpisodeRows.Clear();
        MovieFileRows.Clear();
        SelectedCollectionRow = null;
        StatusMessage = "Loading…";

        IReadOnlyList<MovieFileLoadSnapshot>? snapshots;
        try
        {
            snapshots = await Task.Run(() => BuildMovieCollectionSnapshots(folderPath, _settings))
                .ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            return;
        }

        if (generation != _folderDetailLoadGeneration || snapshots is null)
            return;

        if (snapshots.Count == 0)
        {
            StatusMessage = "No video files in this collection folder.";
            return;
        }

        foreach (var snapshot in snapshots)
        {
            var row = new MovieFileRowViewModel(snapshot.FilePath, snapshot.Tokens)
            {
                YearOverride = snapshot.YearOverride
            };
            row.SetNamingProfile(_settings.ActiveNamingProfile);
            row.RefreshPreview();
            row.SetMissingSubtitlesIgnored(snapshot.MissingSubtitlesIgnored);
            if (snapshot.HasSubtitles)
                row.SetHasSubtitles(true);
            if (snapshot.HasMisplacedSubtitles)
                row.SetHasMisplacedSubtitles(true);
            MovieFileRows.Add(row);
        }

        QueueSubtitleProbeForRows(MovieFileRows
            .Where(r => r.HasSubtitles != true || r.HasMisplacedSubtitles != true)
            .Select(r => (r.SourcePath, (Action<bool, bool>)((has, misplaced) =>
                ApplySubtitleProbeResult(r, has, misplaced))))
            .ToList());

        CollectionFolderName = Path.GetFileName(folderPath);
        MoveMoviesToOwnFolders = false;
        MissingSubtitlesIgnored = SubtitleIgnoreService.IsPathIgnored(folderPath, _settings);
        SelectedCollectionRow = MovieFileRows[0];
        LoadNasDestinations(folderPath);
        StatusMessage = $"Movie collection: {MovieFileRows.Count} movies — select tokens per movie, then Apply all";
    }

    private sealed record MovieFileLoadSnapshot(
        string FilePath,
        List<Token> Tokens,
        string? YearOverride,
        bool MissingSubtitlesIgnored,
        bool HasSubtitles,
        bool HasMisplacedSubtitles);

    private static List<MovieFileLoadSnapshot> BuildMovieCollectionSnapshots(string folderPath, AppSettings settings)
    {
        var files = MediaItemDetector.GetMovieVideoFiles(folderPath, settings);
        var snapshots = new List<MovieFileLoadSnapshot>(files.Count);

        foreach (var file in files)
        {
            var stem = Path.GetFileNameWithoutExtension(file);
            var tokens = FilenameTokenizer.Tokenize(stem);
            TokenBlacklist.Apply(tokens, settings.TokenBlacklist);
            snapshots.Add(new MovieFileLoadSnapshot(
                file,
                tokens,
                FilenameTokenizer.GetYearFromTokens(tokens)?.ToString(),
                SubtitleIgnoreService.IsVideoIgnored(file, settings),
                MediaItemDetector.HasExternalSubtitles(file, settings),
                SubtitleSidecarLocator.HasMisplacedSubtitles(file, settings)));
        }

        return snapshots;
    }

    private void ApplySubtitleProbeResult(MovieFileRowViewModel row, bool has, bool misplaced)
    {
        row.SetHasSubtitles(has);
        row.SetHasMisplacedSubtitles(misplaced);
        row.SetMissingSubtitlesIgnored(SubtitleIgnoreService.IsVideoIgnored(row.SourcePath, _settings));
    }

    private void ApplySubtitleProbeResult(EpisodeRowViewModel row, bool has, bool misplaced)
    {
        row.SetHasSubtitles(has);
        row.SetHasMisplacedSubtitles(misplaced);
        row.SetMissingSubtitlesIgnored(SubtitleIgnoreService.IsVideoIgnored(row.SourcePath, _settings));
    }

    private void LoadCollectionRowTokens(MovieFileRowViewModel row)
    {
        MovieTokens.Clear();
        foreach (var token in row.Tokens)
            MovieTokens.Add(CreateTokenViewModel(token));
        ResetTokenFocus();
    }

    private void UpdateCollectionMovieStatus()
    {
        if (SelectedCollectionRow is null)
        {
            CollectionMovieStatus = string.Empty;
            return;
        }

        var index = MovieFileRows.IndexOf(SelectedCollectionRow);
        CollectionMovieStatus = index >= 0
            ? $"Movie {index + 1} of {MovieFileRows.Count}"
            : string.Empty;
    }

    private void RefreshSelectedCollectionRowPreview()
    {
        if (SelectedCollectionRow is null || SelectedCollectionRow.IsPreviewManual)
            return;

        SelectedCollectionRow.RefreshPreview();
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
        SaveSessionState();
    }

    private void StageFolderForCopy(string folderPath)
    {
        if (!IsPcLibraryActive)
            return;

        _stagedCopyFolders.Add(NormalizeFolderKey(folderPath));
        UpdateStagedCopySummary();
        SaveSessionState();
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
        SaveSessionState();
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

    private IReadOnlyList<string> GetTreeCopySourcePaths()
    {
        var fromTree = FolderSelectionNormalizer.NormalizeTopLevelSelections(_selectedTreePaths);
        if (fromTree.Count > 0)
            return fromTree;

        if (!string.IsNullOrEmpty(_selectedFolderPath) && Directory.Exists(_selectedFolderPath))
            return [_selectedFolderPath];

        return [];
    }

    private List<string> ResolveCopyCandidates(IReadOnlyList<string> sourcePaths)
    {
        if (sourcePaths.Count == 0)
            return [];

        if (sourcePaths.Count == 1)
            return ListCopyCandidates(sourcePaths[0]);

        return sourcePaths
            .Where(IsDirectCopyJobFolder)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private bool IsDirectCopyJobFolder(string path)
    {
        if (!Directory.Exists(path) || IsConfiguredLibraryRoot(path))
            return false;

        var candidates = ListCopyCandidates(path);
        return candidates.Count == 1
            && string.Equals(candidates[0], NormalizeFolderKey(path), StringComparison.OrdinalIgnoreCase);
    }

    private bool IsConfiguredLibraryRoot(string path)
    {
        var normalized = NormalizeFolderKey(path);
        if (!string.IsNullOrEmpty(_settings.PcMoviesPath)
            && string.Equals(normalized, NormalizeFolderKey(_settings.PcMoviesPath), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.IsNullOrEmpty(_settings.PcDocumentariesPath)
            && string.Equals(normalized, NormalizeFolderKey(_settings.PcDocumentariesPath), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.IsNullOrEmpty(_settings.PcSeriesPath)
            && string.Equals(normalized, NormalizeFolderKey(_settings.PcSeriesPath), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.IsNullOrEmpty(_settings.PcBooksPath)
            && string.Equals(normalized, NormalizeFolderKey(_settings.PcBooksPath), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    public bool IsPcMoviesSyntheticRoot(FolderTreeNodeViewModel node) =>
        node.IsSyntheticRoot
        && !string.IsNullOrEmpty(_settings.PcMoviesPath)
        && string.Equals(
            NormalizeFolderKey(node.FullPath),
            NormalizeFolderKey(_settings.PcMoviesPath),
            StringComparison.OrdinalIgnoreCase);

    public bool IsPcDocumentariesSyntheticRoot(FolderTreeNodeViewModel node) =>
        node.IsSyntheticRoot
        && !string.IsNullOrEmpty(_settings.PcDocumentariesPath)
        && string.Equals(
            NormalizeFolderKey(node.FullPath),
            NormalizeFolderKey(_settings.PcDocumentariesPath),
            StringComparison.OrdinalIgnoreCase);

    public bool IsPcSeriesSyntheticRoot(FolderTreeNodeViewModel node) =>
        node.IsSyntheticRoot
        && !string.IsNullOrEmpty(_settings.PcSeriesPath)
        && string.Equals(
            NormalizeFolderKey(node.FullPath),
            NormalizeFolderKey(_settings.PcSeriesPath),
            StringComparison.OrdinalIgnoreCase);

    public bool IsPcBooksSyntheticRoot(FolderTreeNodeViewModel node) =>
        node.IsSyntheticRoot
        && !string.IsNullOrEmpty(_settings.PcBooksPath)
        && string.Equals(
            NormalizeFolderKey(node.FullPath),
            NormalizeFolderKey(_settings.PcBooksPath),
            StringComparison.OrdinalIgnoreCase);

    private static bool IsBookCopyFolder(string path, AppSettings settings) =>
        MediaItemDetector.IsUnderBooksRoot(path, settings)
        && !MediaItemDetector.IsBooksRoot(path, settings);

    public int CountCopiedCandidatesUnderRoot(string rootPath) =>
        GetCopiedCandidatesUnderRoot(rootPath).Count;

    private List<string> GetCopiedCandidatesUnderRoot(string rootPath) =>
        ListCopyCandidates(rootPath)
            .Where(IsCopiedToNas)
            .ToList();

    private bool IsCopiedToNas(string path)
    {
        _nasParentOverrides.TryGetValue(NormalizeFolderKey(path), out var nasParent);
        return _nasComparisonService.Compare(path, _settings, nasParent).Status == NasComparisonStatus.Complete;
    }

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
            .Select(path =>
            {
                _nasParentOverrides.TryGetValue(NormalizeFolderKey(path), out var overrideParent);
                var comparison = _nasComparisonService.Compare(path, _settings, overrideParent);
                return new CopySelectionItem
                {
                    FullPath = path,
                    DisplayName = Path.GetFileName(path),
                    DestinationPath = comparison.DestinationPath,
                    NasStatus = comparison.Status,
                    StatusText = comparison.BadgeText,
                    BytesTotal = comparison.SourceBytes,
                    FileCount = comparison.SourceFileCount,
                    IsSelected = hasStaged
                        ? IsStagedForCopyCandidate(path)
                        : comparison.Status != NasComparisonStatus.Complete
                };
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
        SaveSessionState();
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
        int? overrideYear = null;
        var hasCompleteYear = MovieNamingBuilder.TryParseYearInput(YearOverride, out overrideYear);

        if (_isPreviewNameManual)
        {
            if (!hasCompleteYear)
                return;

            MissingYearWarning = overrideYear is null;
            _suppressPreviewNameCallback = true;
            PreviewName = MovieNamingBuilder.ApplyYearOverride(
                _manualPreviewTitle, overrideYear, _settings.ActiveNamingProfile);
            _suppressPreviewNameCallback = false;
            return;
        }

        var yearForBuild = hasCompleteYear
            ? overrideYear
            : null;
        var result = MovieNamingBuilder.Build(
            MovieTokens.Select(t => t.Model), yearForBuild, _settings.ActiveNamingProfile);
        MissingYearWarning = result.MissingYearWarning;
        _suppressPreviewNameCallback = true;
        PreviewName = result.BaseName;
        _suppressPreviewNameCallback = false;
    }

    partial void OnPreviewNameChanged(string value)
    {
        if (_suppressPreviewNameCallback)
            return;

        if (ShowFolderRenamePanel)
        {
            _isPreviewNameManual = true;
            _manualPreviewTitle = MovieNamingBuilder.StripYearSuffixes(value);
        }
        else if (ShowBookRenamePanel)
        {
            _isPreviewNameManual = true;
            _manualPreviewTitle = value;
        }
    }

    partial void OnYearOverrideChanged(string? value) => RefreshMoviePreview();

    [RelayCommand]
    private void ResetPreviewFromTokens()
    {
        if (ShowCollectionPanel)
        {
            ResetCollectionMovieFromTokens();
            return;
        }

        _isPreviewNameManual = false;
        _manualPreviewTitle = string.Empty;
        RefreshMoviePreview();
    }

    [RelayCommand]
    private void ResetCollectionMovieFromTokens()
    {
        if (SelectedCollectionRow is null)
            return;

        SelectedCollectionRow.IsPreviewManual = false;
        SelectedCollectionRow.RefreshPreview();
        LoadCollectionRowTokens(SelectedCollectionRow);
    }

    [RelayCommand]
    private void AdvanceCollectionMovie()
    {
        if (!ShowCollectionPanel || MovieFileRows.Count == 0)
            return;

        var index = SelectedCollectionRow is null
            ? -1
            : MovieFileRows.IndexOf(SelectedCollectionRow);

        if (index < MovieFileRows.Count - 1)
        {
            SelectedCollectionRow = MovieFileRows[index + 1];
            StatusMessage = $"Movie {index + 2} of {MovieFileRows.Count}";
            return;
        }

        StatusMessage = "Last movie in collection — use Apply all to commit renames.";
    }

    [RelayCommand]
    private void SelectAdjacentCollectionMovie(int direction)
    {
        if (!ShowCollectionPanel || MovieFileRows.Count == 0)
            return;

        var index = SelectedCollectionRow is null
            ? (direction > 0 ? 0 : MovieFileRows.Count - 1)
            : MovieFileRows.IndexOf(SelectedCollectionRow);

        var newIndex = Math.Clamp(index + direction, 0, MovieFileRows.Count - 1);
        SelectedCollectionRow = MovieFileRows[newIndex];
        StatusMessage = $"Movie {newIndex + 1} of {MovieFileRows.Count}";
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
            TokenBlacklist.Apply(row.Tokens, _settings.TokenBlacklist);

        foreach (var row in MovieFileRows)
            TokenBlacklist.Apply(row.Tokens, _settings.TokenBlacklist);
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

        if (ShowFolderRenamePanel)
            RefreshMoviePreview();
        else if (ShowSeasonPanel)
            SyncSeasonFromMovieTokens();
        else if (ShowCollectionPanel)
            RefreshCollectionAfterBlacklistChange();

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
        ApplyBlacklistEverywhere();

        if (ShowFolderRenamePanel)
            RefreshMoviePreview();
        else if (ShowSeasonPanel)
            SyncSeasonFromMovieTokens();
        else if (ShowCollectionPanel)
            RefreshCollectionAfterBlacklistChange();

        StatusMessage = $"Removed \"{entry}\" from blacklist.";
    }

    [RelayCommand]
    private void ToggleToken(TokenViewModel? token)
    {
        if (token is null) return;
        token.IsExcluded = !token.IsExcluded;
        if (ShowFolderRenamePanel)
            RefreshMoviePreview();
        else if (ShowSeasonPanel)
            SyncSeasonFromMovieTokens();
        else if (ShowCollectionPanel)
            RefreshSelectedCollectionRowPreview();
    }

    private void RefreshCollectionAfterBlacklistChange()
    {
        foreach (var row in MovieFileRows)
        {
            TokenBlacklist.Apply(row.Tokens, _settings.TokenBlacklist);
            if (!row.IsPreviewManual && !row.IsPinned)
                row.RefreshPreview();
        }

        if (SelectedCollectionRow is not null)
            LoadCollectionRowTokens(SelectedCollectionRow);
    }

    private void SyncSeasonFromMovieTokens()
    {
        var refTokens = MovieTokens.Select(t => t.Model).ToList();
        var excludedTerms = MovieTokens.Where(t => t.IsExcluded).Select(t => t.Text);
        var seasonNumber = ResolveFolderSeasonNumber();
        foreach (var row in EpisodeRows)
        {
            row.ApplyExcludeFromReference(refTokens);
            row.SetFolderSeasonNumber(seasonNumber);
            row.SetShowName(ShowName, _settings.ActiveNamingProfile);
            if (!row.IsPinned)
                row.ApplyInferredEpisodeTitle(TvNamingBuilder.TryInferEpisodeTitle(row.SourcePath, excludedTerms));
        }
    }

    [RelayCommand]
    private void ClearAllEpisodeTitles()
    {
        foreach (var row in EpisodeRows.Where(r => !r.IsPinned))
            row.ClearEpisodeTitle();

        StatusMessage = "Episode titles cleared.";
    }

    [RelayCommand]
    private async Task DownloadSubtitlesForMovieAsync()
    {
        if (_selectedFolderPath is null || !ShowMoviePanel)
            return;

        var video = MediaItemDetector.GetPrimaryVideoFile(_selectedFolderPath, _settings);
        if (video is null)
        {
            StatusMessage = "No video file found for subtitle download.";
            return;
        }

        MovieNamingBuilder.TryParseYearInput(YearOverride, out var yearOverride);
        var context = SubtitleSearchQueryBuilder.FromMovie(
            video,
            MovieTokens.Select(t => t.Model),
            yearOverride);

        await RunSubtitleDownloadFlowAsync(context, () =>
        {
            MissingSubtitlesWarning = false;
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task DownloadSubtitlesForEpisodeAsync(EpisodeRowViewModel? row)
    {
        if (row is null || !ShowSeasonPanel)
            return;

        var context = SubtitleSearchQueryBuilder.FromEpisode(
            row.SourcePath, ShowName, ResolveFolderSeasonNumber());
        await RunSubtitleDownloadFlowAsync(context, () =>
        {
            row.SetHasSubtitles(true);
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task EditSubtitlesForMovieAsync()
    {
        if (_selectedFolderPath is null || !ShowMoviePanel)
            return;

        var video = MediaItemDetector.GetPrimaryVideoFile(_selectedFolderPath, _settings);
        if (video is null)
        {
            StatusMessage = "No video file found.";
            return;
        }

        await OpenSubtitleEditorAsync(video).ConfigureAwait(true);
        ReprobeMovieSubtitles(video);
    }

    [RelayCommand]
    private async Task EditSubtitlesForEpisodeAsync(EpisodeRowViewModel? row)
    {
        if (row is null)
            return;

        await OpenSubtitleEditorAsync(row.SourcePath).ConfigureAwait(true);
        ReprobeEpisodeSubtitles(row);
    }

    [RelayCommand]
    private async Task EditSubtitlesForCollectionMovieAsync(MovieFileRowViewModel? row)
    {
        if (row is null)
            return;

        await OpenSubtitleEditorAsync(row.SourcePath).ConfigureAwait(true);
        ReprobeCollectionMovieSubtitles(row);
    }

    [RelayCommand]
    private async Task ManageEmbeddedSubtitlesForMovieAsync()
    {
        if (_selectedFolderPath is null || !ShowMoviePanel)
            return;

        var video = MediaItemDetector.GetPrimaryVideoFile(_selectedFolderPath, _settings);
        if (video is null)
        {
            StatusMessage = "No video file found.";
            return;
        }

        await OpenEmbeddedSubtitleDialogAsync(video).ConfigureAwait(true);
        ReprobeMovieSubtitles(video);
    }

    [RelayCommand]
    private async Task ManageEmbeddedSubtitlesForEpisodeAsync(EpisodeRowViewModel? row)
    {
        if (row is null)
            return;

        await OpenEmbeddedSubtitleDialogAsync(row.SourcePath).ConfigureAwait(true);
        ReprobeEpisodeSubtitles(row);
    }

    [RelayCommand]
    private async Task ManageEmbeddedSubtitlesForCollectionMovieAsync(MovieFileRowViewModel? row)
    {
        if (row is null)
            return;

        await OpenEmbeddedSubtitleDialogAsync(row.SourcePath).ConfigureAwait(true);
        ReprobeCollectionMovieSubtitles(row);
    }

    private void ReprobeMovieSubtitles(string videoPath)
    {
        SubtitleDetector.InvalidateCache(videoPath);
        QueueSubtitleProbe(videoPath, (has, misplaced) =>
        {
            MissingSubtitlesWarning = !has && !MissingSubtitlesIgnored;
            MisplacedSubtitlesWarning = misplaced;
        });
    }

    private void ReprobeEpisodeSubtitles(EpisodeRowViewModel row)
    {
        SubtitleDetector.InvalidateCache(row.SourcePath);
        QueueSubtitleProbe(row.SourcePath, (has, misplaced) =>
            ApplySubtitleProbeResult(row, has, misplaced));
    }

    private void ReprobeCollectionMovieSubtitles(MovieFileRowViewModel row)
    {
        SubtitleDetector.InvalidateCache(row.SourcePath);
        QueueSubtitleProbe(row.SourcePath, (has, misplaced) =>
            ApplySubtitleProbeResult(row, has, misplaced));
    }

    private async Task OpenSubtitleEditorAsync(string videoPath)
    {
        var colocated = SubtitleSidecarLocator.FindColocatedSidecars(videoPath, _settings);
        var subfolder = SubtitleSidecarLocator.FindSubfolderSidecars(videoPath, _settings);
        var srtPaths = colocated.Concat(subfolder)
            .Where(p => Path.GetExtension(p).Equals(".srt", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (srtPaths.Count == 0)
        {
            var streams = await EmbeddedSubtitleProbe.ListStreamsAsync(videoPath).ConfigureAwait(true);
            var textStreams = streams.Where(s => s.IsTextBased).ToList();
            if (textStreams.Count == 0)
            {
                MessageBox.Show(
                    "No editable subtitles found — no .srt sidecars and no text-based embedded streams.",
                    "No editable subtitles",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var dlg = new EmbeddedSubtitleDialog(videoPath, streams)
            {
                Owner = Application.Current.MainWindow
            };
            dlg.ShowDialog();
            LogActivity(ActivityCategory.Subtitle, ActivityLevel.Info,
                $"Managed embedded subtitles for {Path.GetFileName(videoPath)}", path: videoPath);

            srtPaths = dlg.ExtractedPaths;
            if (srtPaths.Count == 0)
                return;
        }

        var vm = new SubtitleEditorViewModel();
        vm.SetSidecarPaths(srtPaths);
        if (!vm.LoadFile(srtPaths[0]))
        {
            MessageBox.Show(vm.StatusMessage, "Failed to open subtitle editor", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        vm.SetVideoContext(videoPath, _settings, () => _settingsStore.Save(_settings));

        var editorDlg = new SubtitleEditorWindow(vm) { Owner = Application.Current.MainWindow };
        editorDlg.ShowDialog();

        if (!vm.IsDirty)
            LogActivity(ActivityCategory.Subtitle, ActivityLevel.Info, $"Edited subtitles for {Path.GetFileName(videoPath)}", path: vm.LoadedPath);
    }

    private async Task OpenEmbeddedSubtitleDialogAsync(string videoPath)
    {
        var streams = await EmbeddedSubtitleProbe.ListStreamsAsync(videoPath).ConfigureAwait(true);
        if (streams.Count == 0)
        {
            MessageBox.Show(
                "No embedded subtitle streams found in this video.",
                "No embedded subtitles",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var dlg = new EmbeddedSubtitleDialog(videoPath, streams)
        {
            Owner = Application.Current.MainWindow
        };
        dlg.ShowDialog();
        LogActivity(ActivityCategory.Subtitle, ActivityLevel.Info,
            $"Managed embedded subtitles for {Path.GetFileName(videoPath)}", path: videoPath);
    }

    [RelayCommand]
    private void IgnoreMissingSubtitlesForFolder()
    {
        if (_selectedFolderPath is null)
            return;

        SubtitleIgnoreService.AddIgnore(_selectedFolderPath, _settings);
        _settingsStore.Save(_settings);
        ApplyFolderSubtitleIgnoreState(_selectedFolderPath, ignored: true);
        RefreshSelectedNodeQuality();
        StatusMessage = "Missing subtitle warnings ignored for this folder.";
    }

    [RelayCommand]
    private void UnignoreMissingSubtitlesForFolder()
    {
        if (_selectedFolderPath is null)
            return;

        SubtitleIgnoreService.RemoveIgnore(_selectedFolderPath, _settings);
        _settingsStore.Save(_settings);
        ApplyFolderSubtitleIgnoreState(_selectedFolderPath, ignored: false);
        RefreshSelectedNodeQuality();
        StatusMessage = "Missing subtitle warnings restored for this folder.";
    }

    [RelayCommand]
    private void IgnoreMissingSubtitlesForVideo(string? videoPath)
    {
        if (string.IsNullOrWhiteSpace(videoPath))
            return;

        SubtitleIgnoreService.AddIgnore(videoPath, _settings);
        _settingsStore.Save(_settings);
        ApplyVideoSubtitleIgnoreState(videoPath, ignored: true);
        RefreshSelectedNodeQuality();
    }

    [RelayCommand]
    private void UnignoreMissingSubtitlesForVideo(string? videoPath)
    {
        if (string.IsNullOrWhiteSpace(videoPath))
            return;

        SubtitleIgnoreService.RemoveIgnore(videoPath, _settings);
        _settingsStore.Save(_settings);
        ApplyVideoSubtitleIgnoreState(videoPath, ignored: false);
        RefreshSelectedNodeQuality();
    }

    private void ApplyFolderSubtitleIgnoreState(string folderPath, bool ignored)
    {
        if (ShowMoviePanel && string.Equals(_selectedFolderPath, folderPath, StringComparison.OrdinalIgnoreCase))
        {
            MissingSubtitlesIgnored = ignored;
            if (ignored)
                MissingSubtitlesWarning = false;
            else
            {
                var video = MediaItemDetector.GetPrimaryVideoFile(folderPath, _settings);
                if (video is not null)
                    QueueSubtitleProbe(video, (has, misplaced) =>
                    {
                        MissingSubtitlesWarning = !has && !MissingSubtitlesIgnored;
                        MisplacedSubtitlesWarning = misplaced;
                    });
            }
        }

        if (ShowSeasonPanel && string.Equals(_selectedFolderPath, folderPath, StringComparison.OrdinalIgnoreCase))
        {
            MissingSubtitlesIgnored = ignored;
            foreach (var row in EpisodeRows)
                row.SetMissingSubtitlesIgnored(SubtitleIgnoreService.IsVideoIgnored(row.SourcePath, _settings));
        }

        if (ShowSeriesPanel && string.Equals(_selectedFolderPath, folderPath, StringComparison.OrdinalIgnoreCase))
            MissingSubtitlesIgnored = ignored;

        if (ShowCollectionPanel && string.Equals(_selectedFolderPath, folderPath, StringComparison.OrdinalIgnoreCase))
        {
            MissingSubtitlesIgnored = ignored;
            foreach (var row in MovieFileRows)
                row.SetMissingSubtitlesIgnored(SubtitleIgnoreService.IsVideoIgnored(row.SourcePath, _settings));
        }
    }

    private void ApplyVideoSubtitleIgnoreState(string videoPath, bool ignored)
    {
        var episodeRow = EpisodeRows.FirstOrDefault(r =>
            string.Equals(r.SourcePath, videoPath, StringComparison.OrdinalIgnoreCase));
        if (episodeRow is not null)
            episodeRow.SetMissingSubtitlesIgnored(SubtitleIgnoreService.IsVideoIgnored(videoPath, _settings));

        var movieRow = MovieFileRows.FirstOrDefault(r =>
            string.Equals(r.SourcePath, videoPath, StringComparison.OrdinalIgnoreCase));
        if (movieRow is not null)
            movieRow.SetMissingSubtitlesIgnored(SubtitleIgnoreService.IsVideoIgnored(videoPath, _settings));

        if (!ignored)
            _ = RefreshSubtitleStateAfterRelocateAsync(videoPath);
    }

    [RelayCommand]
    private void IgnoreMissingSubtitlesForCollectionMovie(MovieFileRowViewModel? row)
    {
        if (row is null)
            return;

        IgnoreMissingSubtitlesForVideo(row.SourcePath);
    }

    [RelayCommand]
    private void UnignoreMissingSubtitlesForCollectionMovie(MovieFileRowViewModel? row)
    {
        if (row is null)
            return;

        UnignoreMissingSubtitlesForVideo(row.SourcePath);
    }

    [RelayCommand]
    private void IgnoreMissingSubtitlesForEpisode(EpisodeRowViewModel? row)
    {
        if (row is null)
            return;

        IgnoreMissingSubtitlesForVideo(row.SourcePath);
    }

    [RelayCommand]
    private void UnignoreMissingSubtitlesForEpisode(EpisodeRowViewModel? row)
    {
        if (row is null)
            return;

        UnignoreMissingSubtitlesForVideo(row.SourcePath);
    }

    [RelayCommand]
    private void RelocateMisplacedSubtitlesForMovie()
    {
        if (_selectedFolderPath is null || !ShowMoviePanel)
            return;

        RunCleanUpFolderFlow(_selectedFolderPath);
    }

    [RelayCommand]
    private void RelocateMisplacedSubtitlesForFolder()
    {
        if (_selectedFolderPath is null)
            return;

        if (!ShowCollectionPanel && !ShowSeasonPanel && !ShowMoviePanel && !ShowContainerCleanupPanel)
            return;

        if (ShowSeasonPanel)
        {
            RunRelocateMisplacedSubtitlesForFolderFlow(_selectedFolderPath);
            return;
        }

        RunCleanUpFolderFlow(_selectedFolderPath);
    }

    [RelayCommand]
    private void RelocateMisplacedSubtitles(string? videoPath)
    {
        if (string.IsNullOrWhiteSpace(videoPath))
            return;

        RunRelocateMisplacedSubtitlesFlow(videoPath, RefreshSubtitleStateAfterRelocate);
    }

    private void RefreshSubtitleStateAfterRelocate(string videoPath)
    {
        _ = RefreshSubtitleStateAfterRelocateAsync(videoPath);
    }

    private async Task RefreshSubtitleStateAfterRelocateAsync(string videoPath)
    {
        var status = await ProbeSubtitleStatusAsync(videoPath, CancellationToken.None).ConfigureAwait(false);
        await Application.Current.Dispatcher.InvokeAsync(() =>
        {
            ApplySubtitleStatus(videoPath, status.Has, status.Misplaced);
            RefreshSelectedNodeQuality();
        });
    }

    private void RunCleanUpFolderFlow(string folderPath)
    {
        var scope = _folderCleanupService.ResolveScope(folderPath, _settings);
        var plan = _folderCleanupService.BuildPlan(scope, _settings);
        if (plan.Items.Count == 0)
        {
            var message = scope.VideoPaths.Count == 0
                ? "No movie videos were found to organize in this folder."
                : "This folder is already organized — no changes needed.";
            MessageBox.Show(message, "Clean up folder", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!ConfirmRenamePlan(plan))
            return;

        try
        {
            var result = _folderCleanupService.Execute(plan, scope);
            if (!result.Success)
            {
                MessageBox.Show(result.ErrorMessage, "Clean up folder", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
            {
                MessageBox.Show(result.ErrorMessage, "Clean up folder partially applied", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            RefreshSubtitleStateForFolder(scope.CleanupRoot);
            RefreshFolderTree();
            NavigateToMediaFolder(scope.CleanupRoot);
            LogActivity(
                ActivityCategory.Subtitle,
                ActivityLevel.Info,
                $"Cleaned up folder {Path.GetFileName(scope.CleanupRoot)} ({plan.Items.Count} item(s)).",
                path: scope.CleanupRoot);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Clean up folder", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RunRelocateMisplacedSubtitlesForFolderFlow(string folderPath)
    {
        var plan = _subtitleCoordinator.RelocateService.BuildPlanForFolder(folderPath, _settings);
        if (plan.Items.Count == 0)
        {
            var unassigned = SubtitleSidecarLocator.CountUnassignedMisplacedSubtitles(folderPath, _settings);
            var message = unassigned > 0
                ? $"{unassigned} subtitle file(s) were found in subfolders but could not be matched to a video."
                : "No subtitle files were found in subfolders for this folder.";
            MessageBox.Show(message, "Move subtitles", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!ConfirmRenamePlan(plan))
            return;

        try
        {
            _subtitleCoordinator.RelocateService.Execute(plan);
            RefreshSubtitleStateForFolder(folderPath);
            LogActivity(
                ActivityCategory.Subtitle,
                ActivityLevel.Info,
                $"Moved and renamed {plan.Items.Count} subtitle file(s) in {Path.GetFileName(folderPath)}.",
                path: folderPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Move subtitles", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RefreshSubtitleStateForFolder(string folderPath)
    {
        if (ShowMoviePanel && string.Equals(_selectedFolderPath, folderPath, StringComparison.OrdinalIgnoreCase))
        {
            var video = MediaItemDetector.GetPrimaryVideoFile(folderPath, _settings);
            if (video is not null)
                _ = RefreshSubtitleStateAfterRelocateAsync(video);
        }

        if (ShowCollectionPanel && string.Equals(_selectedFolderPath, folderPath, StringComparison.OrdinalIgnoreCase))
        {
            foreach (var row in MovieFileRows)
                _ = RefreshSubtitleStateAfterRelocateAsync(row.SourcePath);
        }

        if (ShowContainerCleanupPanel
            && string.Equals(_selectedFolderPath, folderPath, StringComparison.OrdinalIgnoreCase))
        {
            RefreshSelectedNodeQuality();
        }

        if (ShowSeasonPanel && string.Equals(_selectedFolderPath, folderPath, StringComparison.OrdinalIgnoreCase))
        {
            foreach (var row in EpisodeRows)
                _ = RefreshSubtitleStateAfterRelocateAsync(row.SourcePath);
        }

        RefreshSelectedNodeQuality();
    }

    private void RunRelocateMisplacedSubtitlesFlow(string videoPath, Action<string>? onSuccess = null)
    {
        var plan = _subtitleCoordinator.RelocateService.BuildPlan(videoPath, _settings);
        if (plan.Items.Count == 0)
        {
            MessageBox.Show(
                "No subtitle files were found in subfolders for this video.",
                "Move subtitles",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (!ConfirmRenamePlan(plan))
            return;

        try
        {
            _subtitleCoordinator.RelocateService.Execute(plan);
            onSuccess?.Invoke(videoPath);
            LogActivity(
                ActivityCategory.Subtitle,
                ActivityLevel.Info,
                $"Moved {plan.Items.Count} subtitle file(s) next to {Path.GetFileName(videoPath)}.",
                path: videoPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Move subtitles", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task RunSubtitleDownloadFlowAsync(SubtitleSearchContext context, Action onSuccess)
    {
        if (string.IsNullOrWhiteSpace(_settings.OpenSubtitlesApiKey))
        {
            MessageBox.Show(
                "Configure your OpenSubtitles API key in Settings before downloading subtitles.",
                "OpenSubtitles",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        try
        {
            StatusMessage = "Searching OpenSubtitles...";
            var includeMachineTranslated = _settings.SubtitleIncludeMachineTranslated;
            var results = await _subtitleCoordinator.SearchService.SearchAsync(
                context,
                _settings,
                includeMachineTranslated).ConfigureAwait(true);

            var duration = await VideoDurationProbe.TryGetDurationAsync(context.VideoPath).ConfigureAwait(true);
            var videoDurationLabel = VideoDurationProbe.FormatDurationOrDash(duration);
            var header = $"{Path.GetFileName(context.VideoPath)} — {VideoDurationProbe.FormatDuration(duration)}";
            var cache = new SubtitleContentCache();

            var dialog = new SubtitlePickDialog(
                header,
                videoDurationLabel,
                results,
                includeMachineTranslated,
                _settings,
                _subtitleCoordinator.DurationProbeService,
                cache,
                includeMachineTranslatedFlag => _subtitleCoordinator.SearchService.SearchAsync(
                    context,
                    _settings,
                    includeMachineTranslatedFlag));

            if (Application.Current.MainWindow is { IsLoaded: true } owner)
                dialog.Owner = owner;

            if (dialog.ShowDialog() != true || dialog.SelectedResult is null)
            {
                StatusMessage = "Subtitle download cancelled.";
                return;
            }

            var sidecarPath = SubtitleSidecarPathBuilder.Build(context.VideoPath, dialog.SelectedResult.Language);
            if (File.Exists(sidecarPath))
            {
                var overwrite = MessageBox.Show(
                    $"A subtitle file already exists:\n{sidecarPath}\n\nOverwrite it?",
                    "Overwrite subtitle",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                if (overwrite != MessageBoxResult.Yes)
                {
                    StatusMessage = "Subtitle download cancelled.";
                    return;
                }
            }

            StatusMessage = "Downloading subtitle...";
            var downloadService = new SubtitleDownloadService(cache: cache);
            var download = await downloadService.DownloadAndSaveAsync(
                dialog.SelectedResult,
                context.VideoPath,
                _settings,
                allowDurationMismatch: false).ConfigureAwait(true);

            if (!download.Success && download.DurationMismatch)
            {
                var proceed = MessageBox.Show(
                    $"{download.Message}\n\nSave this subtitle anyway?",
                    "Duration mismatch",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (proceed == MessageBoxResult.Yes)
                {
                    download = await downloadService.DownloadAndSaveAsync(
                        dialog.SelectedResult,
                        context.VideoPath,
                        _settings,
                        allowDurationMismatch: true).ConfigureAwait(true);
                }
            }

            if (!download.Success)
            {
                LogActivity(ActivityCategory.Subtitle, ActivityLevel.Warning, download.Message, path: context.VideoPath);
                MessageBox.Show(download.Message, "Subtitle download", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            onSuccess();
            RefreshSelectedNodeQuality();
            LogActivity(ActivityCategory.Subtitle, ActivityLevel.Info, download.Message, path: context.VideoPath);
        }
        catch (OpenSubtitlesException ex)
        {
            LogActivity(ActivityCategory.Subtitle, ActivityLevel.Warning, ex.Message, path: context.VideoPath);
            MessageBox.Show(ex.Message, "OpenSubtitles", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            LogActivity(ActivityCategory.Subtitle, ActivityLevel.Error, ex.Message, path: context.VideoPath);
            MessageBox.Show(ex.Message, "Subtitle download", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task LoadSeasonAsync(string seasonPath, int generation)
    {
        MovieTokens.Clear();
        EpisodeRows.Clear();
        StatusMessage = "Loading…";

        SeasonLoadSnapshot? snapshot;
        try
        {
            snapshot = await Task.Run(() => BuildSeasonLoadSnapshot(seasonPath, _settings)).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            return;
        }

        if (generation != _folderDetailLoadGeneration || snapshot is null)
            return;

        if (snapshot.Episodes.Count == 0)
        {
            StatusMessage = "No episode files found in this season folder.";
            return;
        }

        SeasonFolderName = snapshot.SeasonFolderName;
        _folderSeasonNumber = snapshot.SeasonNumber
            ?? TvNamingBuilder.TryResolveFolderSeasonNumber(snapshot.SeasonFolderName, seasonPath);
        ShowName = snapshot.ShowName;
        foreach (var t in snapshot.ReferenceTokens)
            MovieTokens.Add(CreateTokenViewModel(t));

        MissingSubtitlesIgnored = snapshot.MissingSubtitlesIgnored;

        var seasonNumber = ResolveFolderSeasonNumber();
        foreach (var episode in snapshot.Episodes)
        {
            var row = new EpisodeRowViewModel(episode.FilePath, episode.Tokens);
            if (!row.IsPinned)
                row.ApplyInferredEpisodeTitle(episode.InferredTitle);
            row.SetFolderSeasonNumber(seasonNumber);
            row.SetShowName(ShowName, _settings.ActiveNamingProfile);
            row.SetMissingSubtitlesIgnored(episode.MissingSubtitlesIgnored);
            if (episode.HasSubtitles)
                row.SetHasSubtitles(true);
            if (episode.HasMisplacedSubtitles)
                row.SetHasMisplacedSubtitles(true);
            EpisodeRows.Add(row);
        }

        QueueSubtitleProbeForRows(EpisodeRows
            .Where(r => r.HasSubtitles != true || r.HasMisplacedSubtitles != true)
            .Select(r => (r.SourcePath, (Action<bool, bool>)((has, misplaced) =>
                ApplySubtitleProbeResult(r, has, misplaced))))
            .ToList());

        ApplyFolderSeasonToEpisodeRows();
        LoadNasDestinations(seasonPath);
        StatusMessage = $"Season: {EpisodeRows.Count} episodes";
    }

    private sealed record EpisodeLoadSnapshot(
        string FilePath,
        List<Token> Tokens,
        string? InferredTitle,
        bool MissingSubtitlesIgnored,
        bool HasSubtitles,
        bool HasMisplacedSubtitles);

    private sealed record SeasonLoadSnapshot(
        List<EpisodeLoadSnapshot> Episodes,
        List<Token> ReferenceTokens,
        string ShowName,
        string SeasonFolderName,
        int? SeasonNumber,
        bool MissingSubtitlesIgnored);

    private static SeasonLoadSnapshot BuildSeasonLoadSnapshot(string seasonPath, AppSettings settings)
    {
        var files = MediaItemDetector.GetVideoFiles(seasonPath, settings)
            .Where(f => !MediaItemDetector.IsSupplementaryVideoFile(f))
            .ToList();

        if (files.Count == 0)
            return new SeasonLoadSnapshot([], [], string.Empty, string.Empty, null, false);

        var firstStem = Path.GetFileNameWithoutExtension(files[0]);
        var showName = TvNamingBuilder.InferShowNameFromFileName(firstStem);
        if (string.Equals(showName, "Unknown Show", StringComparison.Ordinal))
            showName = TvNamingBuilder.TryInferShowNameFromParentFolder(seasonPath) ?? showName;
        var refTokens = FilenameTokenizer.Tokenize(firstStem);
        TokenBlacklist.Apply(refTokens, settings.TokenBlacklist);

        var excludedTerms = refTokens.Where(t => t.IsExcluded).Select(t => t.Text).ToList();
        var episodes = new List<EpisodeLoadSnapshot>(files.Count);

        foreach (var file in files)
        {
            var stem = Path.GetFileNameWithoutExtension(file);
            var tokens = FilenameTokenizer.Tokenize(stem);
            TokenBlacklist.Apply(tokens, settings.TokenBlacklist);
            episodes.Add(new EpisodeLoadSnapshot(
                file,
                tokens,
                TvNamingBuilder.TryInferEpisodeTitle(file, excludedTerms),
                SubtitleIgnoreService.IsVideoIgnored(file, settings),
                MediaItemDetector.HasExternalSubtitles(file, settings),
                SubtitleSidecarLocator.HasMisplacedSubtitles(file, settings)));
        }

        var originalFolderName = Path.GetFileName(seasonPath);
        var seasonFolderName = TvNamingBuilder.SuggestSeasonFolderName(
            originalFolderName,
            showName,
            settings.ActiveNamingProfile,
            files.Select(Path.GetFileName));
        var seasonNumber = TvNamingBuilder.TryResolveFolderSeasonNumber(originalFolderName)
            ?? TvNamingBuilder.TryResolveFolderSeasonNumber(seasonFolderName);

        return new SeasonLoadSnapshot(
            episodes,
            refTokens,
            showName,
            seasonFolderName,
            seasonNumber,
            SubtitleIgnoreService.IsPathIgnored(seasonPath, settings));
    }

    partial void OnShowNameChanged(string value)
    {
        if (ShowSeasonPanel && !string.IsNullOrWhiteSpace(value))
        {
            var seasonNumber = ResolveFolderSeasonNumber()
                ?? TvNamingBuilder.TryInferSeasonNumberFromFileNames(EpisodeRows.Select(r => r.OriginalFileName));
            if (seasonNumber is not null)
                SeasonFolderName = TvNamingBuilder.BuildSeasonFolderName(value, seasonNumber.Value, _settings.ActiveNamingProfile);
        }

        ApplyFolderSeasonToEpisodeRows();
    }

    partial void OnSeasonFolderNameChanged(string value)
    {
        if (!ShowSeasonPanel)
            return;

        var parsed = TvNamingBuilder.TryResolveFolderSeasonNumber(value, _selectedFolderPath);
        if (parsed is not null)
            _folderSeasonNumber = parsed;

        ApplyFolderSeasonToEpisodeRows();
    }

    private int? ResolveFolderSeasonNumber()
    {
        return TvNamingBuilder.TryResolveFolderSeasonNumber(SeasonFolderName, _selectedFolderPath)
            ?? _folderSeasonNumber;
    }

    private void ApplyFolderSeasonToEpisodeRows()
    {
        var seasonNumber = ResolveFolderSeasonNumber();
        foreach (var row in EpisodeRows)
        {
            row.SetFolderSeasonNumber(seasonNumber);
            row.SetShowName(ShowName, _settings.ActiveNamingProfile);
        }
    }

    [RelayCommand]
    private void ApplyMovie()
    {
        if (ShowSeriesPanel || ShowContainerCleanupPanel)
            ApplyShowFolderInternal(advanceToNext: true);
        else if (ShowBookRenamePanel)
            ApplyBookFolderInternal(advanceToNext: true);
        else if (ShowCollectionPanel)
            AdvanceCollectionMovie();
        else
            ApplyMovieInternal(advanceToNext: true);
    }

    [RelayCommand]
    private void ApplyAndAdvance()
    {
        if (ShowMoviePanel)
            ApplyMovieInternal(advanceToNext: true);
        else if (ShowSeriesPanel || ShowContainerCleanupPanel)
            ApplyShowFolderInternal(advanceToNext: true);
        else if (ShowBookRenamePanel)
            ApplyBookFolderInternal(advanceToNext: true);
        else if (ShowCollectionPanel)
            AdvanceCollectionMovie();
        else if (ShowSeasonPanel)
            ApplySeason();
    }

    [RelayCommand]
    private void ApplyCollection()
    {
        ApplyCollectionInternal(advanceToNext: false);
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

    private bool ConfirmRenamePlan(RenamePlan plan)
    {
        if (plan.Items.Count == 0)
        {
            if (plan.HasConflicts)
            {
                MessageBox.Show(
                    string.Join(Environment.NewLine, plan.Conflicts),
                    "Rename blocked",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }

            return true;
        }

        return new RenamePreviewDialog(plan)
        {
            Owner = Application.Current.MainWindow
        }.ShowDialog() == true;
    }

    private bool TryShowHealthChecklist(PreApplyHealthChecklist checklist)
    {
        if (!checklist.HasFixableIssues)
            return true;

        var dlg = new HealthChecklistDialog(checklist)
        {
            Owner = Application.Current.MainWindow
        };
        if (dlg.ShowDialog() != true)
            return false;

        _downloadSubtitlesAfterRename = dlg.SelectedActions
            .Any(a => a.Kind == PreApplyHealthActionKind.DownloadSubtitles);

        foreach (var action in dlg.SelectedActions)
        {
            if (action.Kind == PreApplyHealthActionKind.IgnoreMissingSubtitles && _selectedFolderPath is not null)
            {
                var video = MediaItemDetector.GetPrimaryVideoFile(_selectedFolderPath, _settings);
                if (video is not null)
                {
                    SubtitleIgnoreService.AddIgnore(video, _settings);
                    _settingsStore.Save(_settings);
                }
            }
        }

        return true;
    }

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

        var baseName = PathSanitizer.CapitalizeFirstLetter(PathSanitizer.SanitizeFileName(PreviewName.Trim()));
        if (string.IsNullOrWhiteSpace(baseName))
        {
            MessageBox.Show("Suggested name cannot be empty.", "Rename", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var oldPath = _selectedFolderPath;
        var checklist = _renameCoordinator.BuildMovieChecklist(
            oldPath,
            MissingYearWarning,
            MissingSubtitlesWarning,
            MissingSubtitlesIgnored,
            MisplacedSubtitlesWarning,
            _settings);
        if (!TryShowHealthChecklist(checklist))
            return;

        var plan = _renameCoordinator.PlanMovieRename(oldPath, baseName, _settings);
        if (!ConfirmRenamePlan(plan))
            return;

        var result = _renameCoordinator.ExecutePlan(plan);
        if (!result.Success)
        {
            MessageBox.Show(result.ErrorMessage, "Rename failed", MessageBoxButton.OK, MessageBoxImage.Error);
            LogActivity(ActivityCategory.Rename, ActivityLevel.Error, "Movie rename failed", result.ErrorMessage, oldPath, updateStatus: false);
            return;
        }

        if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
        {
            MessageBox.Show(result.ErrorMessage, "Rename partially applied", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        if (result.Batch is not null)
        {
            _undoService.Record(result.Batch);
            SaveSessionState();
        }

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
            LogActivity(ActivityCategory.Rename, ActivityLevel.Info, $"Renamed to {baseName}", path: newPath);
            return;
        }

        var nextPath = FolderTreeNavigator.GetAdjacentMediaFolder(newPath, 1);
        if (nextPath is not null)
        {
            NavigateToMediaFolder(nextPath);
            LogActivity(ActivityCategory.Rename, ActivityLevel.Info, $"Renamed to {baseName} → next", path: newPath);
        }
        else
        {
            LogActivity(ActivityCategory.Rename, ActivityLevel.Info, $"Renamed to {baseName} (last in folder)", path: newPath);
            RequestFocusTree?.Invoke();
        }

        if (_downloadSubtitlesAfterRename)
            _ = DownloadSubtitlesForMovieAsync();
    }

    private void ApplyShowFolderInternal(bool advanceToNext)
    {
        if (_selectedFolderPath is null || (!ShowSeriesPanel && !ShowContainerCleanupPanel))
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

        var baseName = PathSanitizer.CapitalizeFirstLetter(PathSanitizer.SanitizeFileName(PreviewName.Trim()));
        if (string.IsNullOrWhiteSpace(baseName))
        {
            MessageBox.Show("Suggested name cannot be empty.", "Rename", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var oldPath = _selectedFolderPath;
        var plan = _renameCoordinator.PlanShowFolderRename(oldPath, baseName);
        if (!ConfirmRenamePlan(plan))
            return;

        var result = _renameCoordinator.ExecutePlan(plan);
        if (!result.Success)
        {
            MessageBox.Show(result.ErrorMessage, "Rename failed", MessageBoxButton.OK, MessageBoxImage.Error);
            var failKind = ShowContainerCleanupPanel ? "Collection container" : "Series";
            LogActivity(ActivityCategory.Rename, ActivityLevel.Error, $"{failKind} rename failed", result.ErrorMessage, oldPath, updateStatus: false);
            return;
        }

        if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
        {
            MessageBox.Show(result.ErrorMessage, "Rename partially applied", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        if (result.Batch is not null)
        {
            _undoService.Record(result.Batch);
            SaveSessionState();
        }

        CanUndo = _undoService.CanUndo;
        PreviewName = baseName;

        var newPath = Path.Combine(Directory.GetParent(oldPath)!.FullName, baseName);
        MigrateStagingAfterRename(oldPath, newPath);
        StageFolderForCopy(newPath);
        RefreshParentAndSelect(newPath);

        var label = ShowContainerCleanupPanel ? "collection" : "series";
        if (!advanceToNext)
        {
            LogActivity(ActivityCategory.Rename, ActivityLevel.Info, $"Renamed {label} to {baseName}", path: newPath);
            return;
        }

        var nextPath = FolderTreeNavigator.GetAdjacentMediaFolder(newPath, 1);
        if (nextPath is not null)
        {
            NavigateToMediaFolder(nextPath);
            LogActivity(ActivityCategory.Rename, ActivityLevel.Info, $"Renamed to {baseName} → next", path: newPath);
        }
        else
        {
            LogActivity(ActivityCategory.Rename, ActivityLevel.Info, $"Renamed to {baseName} (last in folder)", path: newPath);
            RequestFocusTree?.Invoke();
        }
    }

    private void ApplyBookFolderInternal(bool advanceToNext)
    {
        if (_selectedFolderPath is null || !ShowBookRenamePanel)
            return;

        var baseName = PathSanitizer.SanitizeFileName(PreviewName.Trim());
        if (string.IsNullOrWhiteSpace(baseName))
        {
            MessageBox.Show("Folder name cannot be empty.", "Rename", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var oldPath = _selectedFolderPath;
        var plan = _folderOperationService.PlanRename(oldPath, baseName, _settings);
        if (!plan.IsValid)
        {
            MessageBox.Show(plan.ErrorMessage, "Rename folder", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!RenamePathOperations.NeedsRename(plan.SourcePath!, plan.TargetPath!))
        {
            if (advanceToNext)
                NavigateToAdjacentMediaFolder(1);
            return;
        }

        var result = _folderOperationService.ExecuteRename(plan);
        if (!result.Success)
        {
            MessageBox.Show(result.ErrorMessage, "Rename failed", MessageBoxButton.OK, MessageBoxImage.Error);
            LogActivity(ActivityCategory.Rename, ActivityLevel.Error, "Book folder rename failed", result.ErrorMessage, oldPath, updateStatus: false);
            return;
        }

        if (result.Batch is not null)
        {
            _undoService.Record(result.Batch);
            CanUndo = _undoService.CanUndo;
            SaveSessionState();
        }

        var newPath = result.NewPath!;
        PreviewName = baseName;
        MigrateStagingAfterRename(oldPath, newPath);
        StageFolderForCopy(newPath);
        RefreshParentAndSelect(newPath);

        if (!advanceToNext)
        {
            LogActivity(ActivityCategory.Rename, ActivityLevel.Info, $"Renamed book folder to {baseName}", path: newPath);
            return;
        }

        var nextPath = FolderTreeNavigator.GetAdjacentMediaFolder(newPath, 1);
        if (nextPath is not null)
        {
            NavigateToMediaFolder(nextPath);
            LogActivity(ActivityCategory.Rename, ActivityLevel.Info, $"Renamed to {baseName} → next", path: newPath);
        }
        else
        {
            LogActivity(ActivityCategory.Rename, ActivityLevel.Info, $"Renamed to {baseName} (last in folder)", path: newPath);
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
        SaveSessionState();
    }

    private void NavigateToAdjacentMediaFolder(int direction)
    {
        if (_selectedFolderPath is null)
            return;

        var visible = TreeViewVisibleOrder.GetVisibleNodes(GetActiveTreeRoots());
        var currentIndex = -1;
        for (var i = 0; i < visible.Count; i++)
        {
            if (string.Equals(visible[i].FullPath, _selectedFolderPath, StringComparison.OrdinalIgnoreCase))
            {
                currentIndex = i;
                break;
            }
        }

        string? path;
        if (currentIndex >= 0)
        {
            var nextIndex = currentIndex + direction;
            if (nextIndex < 0 || nextIndex >= visible.Count)
            {
                StatusMessage = direction > 0 ? "Last item in folder." : "First item in folder.";
                return;
            }

            path = visible[nextIndex].FullPath;
        }
        else
        {
            path = FolderTreeNavigator.GetAdjacentMediaFolder(_selectedFolderPath, direction);
            if (path is null)
            {
                StatusMessage = direction > 0 ? "Last item in folder." : "First item in folder.";
                return;
            }
        }

        NavigateToMediaFolder(path);
    }

    private void NavigateToMediaFolder(string path) => _ = NavigateToMediaFolderAsync(path);

    private async Task NavigateToMediaFolderAsync(string path)
    {
        var parentPath = Directory.GetParent(path)?.FullName;
        if (parentPath is not null)
        {
            await _treeService.EnsurePathExpandedAsync(GetActiveTreeRoots(), path, EnsureNodeLoadedAsync)
                .ConfigureAwait(true);
            var parentNode = _treeService.FindNodeByPath(GetActiveTreeRoots(), parentPath);
            if (parentNode is not null)
            {
                parentNode.Children.Clear();
                parentNode.IsLoaded = false;
                await LoadChildrenAsync(parentNode).ConfigureAwait(true);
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

    private void ApplyCollectionInternal(bool advanceToNext)
    {
        if (_selectedFolderPath is null || !ShowCollectionPanel)
            return;

        if (MovieFileRows.Any(r => r.MissingYearWarning))
        {
            var warn = MessageBox.Show(
                "One or more movies are missing a year. Apply anyway?",
                "Missing year",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (warn != MessageBoxResult.Yes)
                return;
        }

        var newFolderName = PathSanitizer.CapitalizeFirstLetter(PathSanitizer.SanitizeFileName(CollectionFolderName.Trim()));
        if (string.IsNullOrWhiteSpace(newFolderName))
        {
            MessageBox.Show("Collection folder name cannot be empty.", "Rename", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var movies = MovieFileRows
            .Select(r => new SeasonEpisodeRename(r.SourcePath, r.PreviewName, MoveMoviesToOwnFolders))
            .ToList();

        var oldPath = _selectedFolderPath;
        var plan = _renameCoordinator.PlanMovieCollectionRename(oldPath, newFolderName, movies, _settings);
        if (!ConfirmRenamePlan(plan))
            return;

        var result = _renameCoordinator.ExecutePlan(plan);
        if (!result.Success)
        {
            MessageBox.Show(result.ErrorMessage, "Rename failed", MessageBoxButton.OK, MessageBoxImage.Error);
            LogActivity(ActivityCategory.Rename, ActivityLevel.Error, "Collection rename failed", result.ErrorMessage, oldPath, updateStatus: false);
            return;
        }

        if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
        {
            MessageBox.Show(result.ErrorMessage, "Rename partially applied", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        if (result.Batch is not null)
        {
            _undoService.Record(result.Batch);
            SaveSessionState();
        }

        CanUndo = _undoService.CanUndo;
        CollectionFolderName = newFolderName;

        var parent = Directory.GetParent(oldPath)?.FullName;
        var newPath = parent is not null ? Path.Combine(parent, newFolderName) : oldPath;
        MigrateStagingAfterRename(oldPath, newPath);
        StageFolderForCopy(newPath);
        RefreshParentAndSelect(newPath);

        if (!advanceToNext)
        {
            LogActivity(ActivityCategory.Rename, ActivityLevel.Info, $"Renamed collection ({movies.Count} movies).", path: newPath);
            return;
        }

        var nextPath = FolderTreeNavigator.GetAdjacentMediaFolder(newPath, 1);
        if (nextPath is not null)
        {
            NavigateToMediaFolder(nextPath);
            LogActivity(ActivityCategory.Rename, ActivityLevel.Info, $"Renamed {movies.Count} movies → next", path: newPath);
        }
        else
        {
            LogActivity(ActivityCategory.Rename, ActivityLevel.Info, $"Renamed {movies.Count} movies (last in folder)", path: newPath);
            RequestFocusTree?.Invoke();
        }
    }


    [RelayCommand]
    private void ApplySeason()
    {
        if (_selectedFolderPath is null || !ShowSeasonPanel) return;

        CommitPendingEdits?.Invoke();

        var newSeasonName = PathSanitizer.CapitalizeFirstLetter(PathSanitizer.SanitizeFileName(SeasonFolderName.Trim()));
        if (string.IsNullOrWhiteSpace(newSeasonName))
        {
            MessageBox.Show("Season folder name cannot be empty.", "Rename", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        newSeasonName = TvNamingBuilder.NormalizeSeasonFolderName(newSeasonName, ShowName, _settings.ActiveNamingProfile);

        var episodes = EpisodeRows
            .Select(r => new SeasonEpisodeRename(r.SourcePath, r.PreviewName))
            .ToList();

        var seasonChecklist = _renameCoordinator.BuildSeasonChecklist(
            EpisodeRows.Select(r => (r.HasSubtitles == false, r.IsMissingSubtitlesIgnored, r.HasMisplacedSubtitles == true)).ToList(),
            _settings);
        if (!TryShowHealthChecklist(seasonChecklist))
            return;

        var plan = _renameCoordinator.PlanSeasonRename(_selectedFolderPath, newSeasonName, episodes, _settings);
        if (!ConfirmRenamePlan(plan))
            return;

        var result = _renameCoordinator.ExecutePlan(plan);

        if (!result.Success)
        {
            MessageBox.Show(result.ErrorMessage, "Rename failed", MessageBoxButton.OK, MessageBoxImage.Error);
            LogActivity(ActivityCategory.Rename, ActivityLevel.Error, "Season rename failed", result.ErrorMessage, _selectedFolderPath, updateStatus: false);
            return;
        }

        if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
        {
            MessageBox.Show(result.ErrorMessage, "Rename partially applied", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        if (result.Batch is not null)
        {
            _undoService.Record(result.Batch);
            SaveSessionState();
        }

        CanUndo = _undoService.CanUndo;
        LogActivity(ActivityCategory.Rename, ActivityLevel.Info, "Season renamed.", path: _selectedFolderPath);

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
            SaveSessionState();
            LogActivity(ActivityCategory.Undo, ActivityLevel.Info, "Undo completed.");
            if (_selectedFolderPath is not null)
                RefreshParentAndSelect(_selectedFolderPath);
        }
    }

    [RelayCommand]
    private void VerifySelectedOnNas()
    {
        if (_selectedFolderPath is null || !IsPcLibraryActive)
            return;

        _nasParentOverrides.TryGetValue(NormalizeFolderKey(_selectedFolderPath), out var nasParent);
        var result = _nasComparisonService.Compare(_selectedFolderPath, _settings, nasParent);
        var node = _treeService.FindNodeByPath(GetActiveTreeRoots(), _selectedFolderPath);
        if (node is not null)
        {
            node.NasStatus = result.Status;
            node.BadgeText = result.BadgeText;
            node.StatusToolTip = result.Message;
        }

        StatusMessage = $"{Path.GetFileName(_selectedFolderPath)}: {result.Message}";
    }

    [RelayCommand]
    private void ShowActivityLog()
    {
        var dlg = new ActivityLogDialog(_activityLogService)
        {
            Owner = Application.Current.MainWindow
        };
        dlg.ShowDialog();
    }

    [RelayCommand]
    private void ShowKeyboardShortcuts()
    {
        var dlg = new KeyboardShortcutsDialog
        {
            Owner = Application.Current.MainWindow
        };
        dlg.ShowDialog();
    }

    [RelayCommand]
    private void PauseTransferQueue()
    {
        _transferCoordinator.QueueService.Pause();
        IsTransferPaused = true;
        StatusMessage = "Transfer queue will pause after the current folder.";
    }

    [RelayCommand]
    private void ResumeTransferQueue()
    {
        _transferCoordinator.QueueService.Resume();
        IsTransferPaused = false;
        StatusMessage = "Transfer queue resumed.";
    }

    [RelayCommand]
    private void ScheduleCopyTonight()
    {
        if (!IsPcLibraryActive)
            return;

        var sources = GetTreeCopySourcePaths();
        if (sources.Count == 0)
            return;

        var candidates = ResolveCopyCandidates(sources);
        if (candidates.Count == 0)
            return;

        var runAt = DateTime.Today.AddHours(2);
        if (runAt <= DateTime.Now)
            runAt = runAt.AddDays(1);

        _sessionState.ScheduledCopyAtLocal = runAt;
        _sessionState.TransferQueue = candidates
            .Select(p => new TransferQueueItem { SourcePath = p })
            .ToList();
        ScheduledCopySummary = $"Scheduled copy: {runAt:g}";
        SaveSessionState();
        StatusMessage = ScheduledCopySummary;
    }

    [RelayCommand]
    private void AddSelectedToRenameQueue()
    {
        if (_selectedFolderPath is null || !Directory.Exists(_selectedFolderPath))
            return;

        _sessionState.RenameQueue.RemoveAll(q =>
            string.Equals(q.SourcePath, _selectedFolderPath, StringComparison.OrdinalIgnoreCase));

        var episodeRenames = ShowSeasonPanel
            ? EpisodeRows.Select(r => new SeasonEpisodeRename(r.SourcePath, r.PreviewName)).ToList()
            : [];

        var proposedName = ShowSeasonPanel
            ? SeasonFolderName
            : ShowCollectionPanel
                ? CollectionFolderName
                : PreviewName;

        var plan = ShowMoviePanel
            ? _renameCoordinator.PlanMovieRename(_selectedFolderPath, PreviewName, _settings)
            : ShowSeriesPanel || ShowContainerCleanupPanel
                ? _renameCoordinator.PlanShowFolderRename(_selectedFolderPath, PreviewName)
                : ShowCollectionPanel
                    ? _renameCoordinator.PlanMovieCollectionRename(
                        _selectedFolderPath,
                        CollectionFolderName,
                        MovieFileRows.Select(r => new SeasonEpisodeRename(r.SourcePath, r.PreviewName, MoveMoviesToOwnFolders)).ToList(),
                        _settings)
                    : ShowSeasonPanel
                        ? _renameCoordinator.PlanSeasonRename(_selectedFolderPath, SeasonFolderName, episodeRenames, _settings)
                        : null;

        _sessionState.RenameQueue.Add(_renameCoordinator.CreateQueueItem(
            _selectedFolderPath,
            proposedName,
            plan,
            episodeRenames));
        SaveSessionState();
        StatusMessage = $"Added to rename queue ({_sessionState.RenameQueue.Count}).";
    }

    [RelayCommand]
    private void ShowRenameQueue()
    {
        if (_sessionState.RenameQueue.Count == 0)
        {
            MessageBox.Show("Rename queue is empty.", "Rename queue", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dlg = new RenameQueueDialog(_sessionState.RenameQueue)
        {
            Owner = Application.Current.MainWindow
        };
        dlg.ShowDialog();
        SaveSessionState();
        UpdateRenameQueueSummary();
    }

    [RelayCommand]
    private void ApplyRenameQueue()
    {
        var applyResult = _renameCoordinator.ApplyRenameQueue(_sessionState.RenameQueue, _settings);
        if (applyResult.AttemptedCount == 0)
        {
            StatusMessage = "Rename queue is empty.";
            return;
        }

        foreach (var batch in applyResult.Batches)
            _undoService.Record(batch);

        CanUndo = _undoService.CanUndo;
        SaveSessionState();
        RefreshFolderTree();
        LogActivity(
            ActivityCategory.Rename,
            applyResult.FailedCount > 0 ? ActivityLevel.Warning : ActivityLevel.Info,
            $"Applied rename queue: {applyResult.SucceededCount} succeeded, {applyResult.FailedCount} failed.");
    }

    [RelayCommand]
    private async Task CopyToNasAsync()
    {
        if (!IsPcLibraryActive)
            return;

        var sources = GetTreeCopySourcePaths();
        if (sources.Count == 0)
        {
            MessageBox.Show("Select a folder to copy.", "Copy to NAS", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var candidates = ResolveCopyCandidates(sources);
        if (candidates.Count == 0)
        {
            MessageBox.Show(
                sources.Count > 1
                    ? "No copyable folders in the current selection. Select movie, show, or season folders."
                    : "No movie, season, or book folders found to copy. Select a library root or a media/book folder.",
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
            _sessionState.TransferQueue = folders
                .Select(f => new TransferQueueItem { SourcePath = f })
                .ToList();
            SaveSessionState();
            summary = await _transferCoordinator.QueueService.RunAsync(
                _sessionState.TransferQueue,
                _settings,
                progress,
                token,
                nasOverrides);
            SaveSessionState();
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
            summary = new TransferSummary { Items = [] };
            LogActivity(ActivityCategory.Copy, ActivityLevel.Warning, "Transfer cancelled.");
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
            LogActivity(ActivityCategory.Copy, ActivityLevel.Error, "Transfer failed.", ex.Message);
            TransferPhaseLabel = "Failed";
            TransferMessage = ex.Message;
        }
        finally
        {
            _transferCts?.Dispose();
            _transferCts = null;
            CanCancelTransfer = false;
            ShowTransferProgress = false;
            RefreshTreeBadgesAfterTransfer();
        }

        if (cancelled)
            return;

        var msg = summary.FormatSummaryMessage();
        LogActivity(
            ActivityCategory.Copy,
            summary.FailureCount > 0 ? ActivityLevel.Warning : ActivityLevel.Info,
            msg);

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
        RecordCopyHistory(summary);
        RefreshAfterTransfer(folders, refreshRoot);
    }

    private async Task RunScheduledCopyIfDueAsync()
    {
        if (_sessionState.ScheduledCopyAtLocal is not { } runAt || runAt > DateTime.Now)
            return;

        if (ShowTransferProgress || _sessionState.TransferQueue.Count == 0)
            return;

        _sessionState.ScheduledCopyAtLocal = null;
        ScheduledCopySummary = string.Empty;
        SaveSessionState();

        _transferCts = new CancellationTokenSource();
        ShowTransferProgress = true;
        CanCancelTransfer = true;
        try
        {
            var progress = new Progress<TransferProgressInfo>(UpdateTransferProgress);
            var nasOverrides = BuildNasOverridesForFolders(_sessionState.TransferQueue.Select(q => q.SourcePath).ToList());
            var summary = await _transferCoordinator.QueueService.RunAsync(
                _sessionState.TransferQueue,
                _settings,
                progress,
                _transferCts.Token,
                nasOverrides);
            RecordCopyHistory(summary);
            StatusMessage = summary.FormatSummaryMessage();
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Scheduled transfer cancelled.";
        }
        finally
        {
            _transferCts?.Dispose();
            _transferCts = null;
            CanCancelTransfer = false;
            ShowTransferProgress = false;
            RefreshTreeBadgesAfterTransfer();
            SaveSessionState();
        }
    }

    private void RecordCopyHistory(TransferSummary summary)
    {
        foreach (var item in summary.Items)
        {
            _sessionState.CopyHistory.Add(new CopyHistoryEntry
            {
                SourcePath = item.SourcePath,
                DestinationPath = item.DestinationPath,
                Success = item.Success,
                Error = item.Error,
                StartedAt = item.StartedAt ?? DateTime.UtcNow,
                FinishedAt = item.FinishedAt ?? DateTime.UtcNow,
                BytesTotal = item.BytesTotal,
                FileCount = item.FileCount,
                AverageMegabytesPerSecond = item.AverageMegabytesPerSecond,
                DiagnosticHint = item.DiagnosticHint
            });

            LogActivity(
                ActivityCategory.Copy,
                item.Success ? ActivityLevel.Info : ActivityLevel.Error,
                item.Success
                    ? $"Copied {Path.GetFileName(item.SourcePath)} ({item.AverageMegabytesPerSecond:F1} MB/s)"
                    : $"Copy failed: {Path.GetFileName(item.SourcePath)}",
                string.IsNullOrWhiteSpace(item.DiagnosticHint) ? item.Error : item.DiagnosticHint,
                item.SourcePath,
                updateStatus: false);
        }

        _sessionState.CopyHistory = _sessionState.CopyHistory
            .OrderByDescending(h => h.FinishedAt)
            .Take(500)
            .ToList();
        SaveSessionState();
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
        var documentariesPc = NormalizePath(_settings.PcDocumentariesPath);
        var seriesPc = NormalizePath(_settings.PcSeriesPath);
        var booksPc = NormalizePath(_settings.PcBooksPath);

        if (!string.IsNullOrEmpty(moviesPc)
            && first.StartsWith(moviesPc, StringComparison.OrdinalIgnoreCase)
            && folders.Count > 1)
            return moviesPc;

        if (!string.IsNullOrEmpty(documentariesPc)
            && first.StartsWith(documentariesPc, StringComparison.OrdinalIgnoreCase)
            && folders.Count > 1)
            return documentariesPc;

        if (!string.IsNullOrEmpty(seriesPc)
            && first.StartsWith(seriesPc, StringComparison.OrdinalIgnoreCase)
            && folders.Count > 1)
            return seriesPc;

        if (!string.IsNullOrEmpty(booksPc)
            && first.StartsWith(booksPc, StringComparison.OrdinalIgnoreCase)
            && folders.Count > 1)
            return booksPc;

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
            ShowBookRenamePanel = false;
            ShowSeasonPanel = false;
            ShowCollectionPanel = false;
            MovieTokens.Clear();
            EpisodeRows.Clear();
            MovieFileRows.Clear();
            _selectedFolderPath = refreshRoot;
            SelectedTreePath = refreshRoot;
        }
    }

    private static string NormalizePath(string path) =>
        string.IsNullOrWhiteSpace(path)
            ? string.Empty
            : Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

    private void RefreshTreeBadgesAfterTransfer()
    {
        foreach (var root in PcTreeRoots)
            RefreshNodeBadgesRecursive(root);
    }

    private void RefreshNodeBadgesRecursive(FolderTreeNodeViewModel node)
    {
        if (!node.IsLoaded)
            return;

        foreach (var child in node.Children)
        {
            ApplyNodeStatus(child);
            RefreshNodeBadgesRecursive(child);
        }

        UpdateDescendantQualityFromChildren(node);
    }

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
        TransferPhaseLabel = info.PhaseStatusLabel;
        IsTransferIndeterminate = info.Phase == TransferPhase.Preparing;
        StatusMessage = info.Message;
    }

    partial void OnCanCancelTransferChanged(bool value) => CancelTransferCommand.NotifyCanExecuteChanged();

    [RelayCommand]
    private void CreateChildFolder(FolderTreeNodeViewModel? target)
    {
        var node = ResolveTreeNode(target);
        if (node is null)
        {
            var roots = GetActiveTreeRoots();
            if (roots.Count == 1)
                node = roots[0];
            else
            {
                MessageBox.Show("Select a folder in the tree first.", "New folder",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
        }

        var dlg = new FolderNameDialog("Enter a name for the new folder:");
        if (Application.Current.MainWindow is Window owner)
            dlg.Owner = owner;
        if (dlg.ShowDialog() != true)
            return;

        var plan = _folderOperationService.PlanCreate(node.FullPath, dlg.FolderName, _settings);
        if (!plan.IsValid)
        {
            MessageBox.Show(plan.ErrorMessage, "New folder", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var result = _folderOperationService.ExecuteCreate(plan);
        if (!result.Success)
        {
            MessageBox.Show(result.ErrorMessage, "New folder", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        RefreshParentAndSelect(result.NewPath!);
        LogActivity(ActivityCategory.Folder, ActivityLevel.Info, $"Created folder {plan.FolderName}", path: result.NewPath);
    }

    [RelayCommand]
    private void RenameTreeFolder(FolderTreeNodeViewModel? target)
    {
        var node = ResolveTreeNode(target);
        if (node is null || node.IsSyntheticRoot)
            return;

        var dlg = new FolderNameDialog("Enter a new folder name:", node.Name);
        if (Application.Current.MainWindow is Window owner)
            dlg.Owner = owner;
        if (dlg.ShowDialog() != true)
            return;

        var plan = _folderOperationService.PlanRename(node.FullPath, dlg.FolderName, _settings);
        if (!plan.IsValid)
        {
            MessageBox.Show(plan.ErrorMessage, "Rename folder", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var result = _folderOperationService.ExecuteRename(plan);
        if (!result.Success)
        {
            MessageBox.Show(result.ErrorMessage, "Rename folder", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (result.Batch is not null)
        {
            _undoService.Record(result.Batch);
            CanUndo = _undoService.CanUndo;
        }

        ApplyPathRemap(result.OldPath!, result.NewPath!);
        RefreshParentAndSelect(result.NewPath!);
        LogActivity(ActivityCategory.Folder, ActivityLevel.Info, $"Renamed folder to {plan.FolderName}", path: result.NewPath);
    }

    [RelayCommand]
    private void MoveLooseMovieToOwnFolder(FolderTreeNodeViewModel? target)
    {
        var targets = ResolveLooseMovieTargets(target);
        if (targets.Count == 0)
            return;

        var plan = _renameCoordinator.PlanLooseMovieWrapToFolder(targets, _settings);
        if (!ConfirmRenamePlan(plan))
            return;

        var result = _renameCoordinator.ExecutePlan(plan);
        if (!result.Success)
        {
            MessageBox.Show(result.ErrorMessage, "Move to own folder", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (result.Batch is not null)
        {
            _undoService.Record(result.Batch);
            CanUndo = _undoService.CanUndo;
        }

        var videoMoves = result.Batch?.Pairs
            .Where(p => MediaItemDetector.IsVideoFile(p.OldFullPath, _settings))
            .ToList() ?? [];

        foreach (var pair in videoMoves)
        {
            var newFolderPath = Directory.GetParent(pair.NewFullPath)?.FullName;
            if (newFolderPath is not null)
                ApplyPathRemap(pair.OldFullPath, newFolderPath);
        }

        var parentPath = Directory.GetParent(targets[0])?.FullName;
        if (parentPath is null)
            return;

        if (targets.Count == 1 && videoMoves.Count == 1)
        {
            var newFolderPath = Directory.GetParent(videoMoves[0].NewFullPath)?.FullName;
            if (newFolderPath is not null)
            {
                RefreshParentAndSelect(newFolderPath);
                LogActivity(ActivityCategory.Folder, ActivityLevel.Info, $"Moved into folder: {Path.GetFileName(newFolderPath)}", path: newFolderPath);
                return;
            }
        }

        RefreshNodeChildren(parentPath);
        ClearTreeMultiSelection();
        if (FindTreeNodeByPath(parentPath) is FolderTreeNodeViewModel parentNode)
            TreeNodeSelectRequested?.Invoke(parentNode);
        SetTreeSelection(parentPath, [parentPath]);
        StatusMessage = targets.Count == 1
            ? "Moved movie to its own folder"
            : $"Moved {targets.Count} movies to their own folders";
    }

    private IReadOnlyList<string> ResolveLooseMovieTargets(FolderTreeNodeViewModel? target)
    {
        if (_selectedTreePaths.Count > 1)
        {
            return _selectedTreePaths
                .Where(p => FindTreeNodeByPath(p)?.IsLooseMovieFile == true)
                .ToList();
        }

        if (target is not null && target.IsLooseMovieFile)
            return [target.FullPath];

        if (_selectedTreePaths.Count > 0)
        {
            return _selectedTreePaths
                .Where(p => FindTreeNodeByPath(p)?.IsLooseMovieFile == true)
                .ToList();
        }

        return [];
    }

    [RelayCommand]
    private void DeleteAllCopiedMovies(FolderTreeNodeViewModel? target) =>
        DeleteAllCopiedUnderRoot(target, "movie");

    [RelayCommand]
    private void DeleteAllCopiedDocumentaries(FolderTreeNodeViewModel? target) =>
        DeleteAllCopiedUnderRoot(target, "documentary");

    [RelayCommand]
    private void DeleteAllCopiedSeries(FolderTreeNodeViewModel? target) =>
        DeleteAllCopiedUnderRoot(target, "series");

    [RelayCommand]
    private void DeleteAllCopiedBooks(FolderTreeNodeViewModel? target) =>
        DeleteAllCopiedUnderRoot(target, "book");

    private void DeleteAllCopiedUnderRoot(FolderTreeNodeViewModel? target, string itemKind)
    {
        if (!IsPcLibraryActive || target is null)
            return;

        var isValidRoot = itemKind switch
        {
            "movie" => IsPcMoviesSyntheticRoot(target),
            "documentary" => IsPcDocumentariesSyntheticRoot(target),
            "series" => IsPcSeriesSyntheticRoot(target),
            "book" => IsPcBooksSyntheticRoot(target),
            _ => false
        };
        if (!isValidRoot)
            return;

        var (itemLabel, itemLabelPlural, emptyMessage, emptyTitle) = itemKind switch
        {
            "movie" => ("movie", "movies",
                "No movies are marked as copied on NAS.", "Delete copied movies"),
            "documentary" => ("documentary", "documentaries",
                "No documentaries are marked as copied on NAS.", "Delete copied documentaries"),
            "book" => ("book", "books",
                "No books are marked as copied on NAS.", "Delete copied books"),
            _ => ("series", "series",
                "No series are marked as copied on NAS.", "Delete copied series")
        };

        var copied = GetCopiedCandidatesUnderRoot(target.FullPath);
        if (copied.Count == 0)
        {
            MessageBox.Show(
                emptyMessage,
                emptyTitle,
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        TryDeleteFolders(
            copied,
            title: $"Delete copied {itemLabelPlural}",
            buildMessage: plans => BuildDeleteCopiedConfirmationMessage(plans, itemLabel, itemLabelPlural));
    }

    [RelayCommand]
    private void DeleteTreeFolder(FolderTreeNodeViewModel? target)
    {
        var rawTargets = ResolveDeleteTargets(target);
        if (rawTargets.Count == 0)
            return;

        var targets = FolderSelectionNormalizer.NormalizeTopLevelSelections(rawTargets);
        if (targets.Count == 0)
            return;

        TryDeleteFolders(targets, title: null, buildMessage: null);
    }

    private void TryDeleteFolders(
        IReadOnlyList<string> targets,
        string? title,
        Func<IReadOnlyList<(FolderOperationPlan Plan, string Name)>, string>? buildMessage)
    {
        var plans = new List<(FolderOperationPlan Plan, string Name)>();
        foreach (var path in targets)
        {
            var plan = _folderOperationService.PlanDelete(path, _settings);
            if (!plan.IsValid)
            {
                MessageBox.Show(plan.ErrorMessage, "Delete folder", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            plans.Add((plan, Path.GetFileName(path) ?? path));
        }

        var message = buildMessage?.Invoke(plans) ?? BuildDeleteConfirmationMessage(plans);
        var dialogTitle = title ?? (plans.Count == 1 ? "Delete folder" : $"Delete {plans.Count} folders?");
        var confirm = MessageBox.Show(message, dialogTitle, MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes)
            return;

        ExecuteConfirmedDeletes(plans, targets);
    }

    private void ExecuteConfirmedDeletes(
        IReadOnlyList<(FolderOperationPlan Plan, string Name)> plans,
        IReadOnlyList<string> targets)
    {
        var ordered = plans
            .OrderByDescending(p => p.Plan.SourcePath!.Count(c => c == Path.DirectorySeparatorChar || c == Path.AltDirectorySeparatorChar))
            .ToList();

        var parentsToRefresh = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var wasPrimaryRemoved = _selectedFolderPath is not null && targets.Any(t =>
            string.Equals(_selectedFolderPath, t, StringComparison.OrdinalIgnoreCase)
            || MediaPathGuard.IsDescendantOf(_selectedFolderPath, t));

        foreach (var (plan, name) in ordered)
        {
            var deletedPath = plan.SourcePath!;
            var parentPath = Directory.GetParent(deletedPath)?.FullName;

            var result = _folderOperationService.ExecuteDelete(plan);
            if (!result.Success)
            {
                MessageBox.Show(result.ErrorMessage, "Delete folder", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            ApplyPathRemoval(deletedPath);
            if (parentPath is not null)
                parentsToRefresh.Add(parentPath);
        }

        foreach (var parentPath in parentsToRefresh)
            RefreshNodeChildren(parentPath);

        ClearTreeMultiSelection();

        if (wasPrimaryRemoved)
            ClearDetailPanel();

        StatusMessage = ordered.Count == 1
            ? $"Deleted folder {ordered[0].Name}"
            : $"Deleted {ordered.Count} folders";
    }

    private IReadOnlyList<string> ResolveDeleteTargets(FolderTreeNodeViewModel? target)
    {
        if (_selectedTreePaths.Count > 1)
            return _selectedTreePaths.ToList();

        if (target is not null && !target.IsSyntheticRoot)
        {
            if (target.IsLooseMovieFile)
                return [];
            return [target.FullPath];
        }

        if (_selectedTreePaths.Count > 0)
            return _selectedTreePaths
                .Where(p => FindTreeNodeByPath(p)?.IsLooseMovieFile != true)
                .ToList();

        if (!string.IsNullOrEmpty(SelectedTreePath))
            return [SelectedTreePath];

        return [];
    }

    private static string BuildDeleteConfirmationMessage(IReadOnlyList<(FolderOperationPlan Plan, string Name)> plans)
    {
        if (plans.Count == 1)
        {
            var (plan, name) = plans[0];
            return plan.ItemCount > 0
                ? $"Delete \"{name}\"?\n\n{plan.WarningMessage}"
                : $"Delete \"{name}\"?";
        }

        var lines = plans.Take(10).Select(p => $"• {p.Name}").ToList();
        var body = string.Join("\n", lines);
        if (plans.Count > 10)
            body += $"\n… and {plans.Count - 10} more";

        var hasContents = plans.Any(p => p.Plan.ItemCount > 0);
        if (hasContents)
            body += "\n\nSome folders contain files and will be permanently deleted. This cannot be undone.";

        return body;
    }

    private static string BuildDeleteCopiedConfirmationMessage(
        IReadOnlyList<(FolderOperationPlan Plan, string Name)> plans,
        string itemLabel,
        string itemLabelPlural)
    {
        var lines = plans.Take(10).Select(p => $"• {p.Name}").ToList();
        var body = string.Join("\n", lines);
        if (plans.Count > 10)
            body += $"\n… and {plans.Count - 10} more";

        var countLabel = plans.Count == 1 ? itemLabel : itemLabelPlural;
        return $"Delete {plans.Count} {countLabel} that are complete on NAS?\n\n{body}\n\nPC copies will be permanently deleted. This cannot be undone.";
    }

    public bool CanDropFolderOn(string sourcePath, string destParentPath) =>
        _folderOperationService.PlanMove(sourcePath, destParentPath, _settings).IsValid;

    public bool CanDropFoldersOn(IReadOnlyList<string> sourcePaths, string destParentPath)
    {
        var normalized = FolderSelectionNormalizer.NormalizeTopLevelSelections(sourcePaths);
        return normalized.Count > 0
            && normalized.All(p => CanDropFolderOn(p, destParentPath));
    }

    public bool TryMoveTreeFolder(string sourcePath, string destParentPath) =>
        TryMoveTreeFolders([sourcePath], destParentPath);

    public bool TryMoveTreeFolders(IReadOnlyList<string> sourcePaths, string destParentPath)
    {
        var normalized = FolderSelectionNormalizer.NormalizeTopLevelSelections(sourcePaths);
        if (normalized.Count == 0)
            return false;

        var plans = new List<(FolderOperationPlan Plan, string? OldParent)>();
        foreach (var source in normalized)
        {
            var plan = _folderOperationService.PlanMove(source, destParentPath, _settings);
            if (!plan.IsValid)
            {
                MessageBox.Show(plan.ErrorMessage, "Move folder", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            plans.Add((plan, Directory.GetParent(source)?.FullName));
        }

        var parentsToRefresh = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { destParentPath };
        string? lastNewPath = null;

        foreach (var (plan, oldParent) in plans)
        {
            var result = _folderOperationService.ExecuteMove(plan);
            if (!result.Success)
            {
                MessageBox.Show(result.ErrorMessage, "Move folder", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            if (result.Batch is not null)
            {
                _undoService.Record(result.Batch);
                CanUndo = _undoService.CanUndo;
            }

            ApplyPathRemap(result.OldPath!, result.NewPath!);

            if (oldParent is not null
                && !string.Equals(oldParent, destParentPath, StringComparison.OrdinalIgnoreCase))
            {
                parentsToRefresh.Add(oldParent);
            }

            lastNewPath = result.NewPath;
        }

        foreach (var parentPath in parentsToRefresh)
            RefreshNodeChildren(parentPath);

        if (lastNewPath is not null)
            RefreshParentAndSelect(lastNewPath);

        StatusMessage = normalized.Count == 1
            ? $"Moved folder to {Path.GetFileName(destParentPath)}"
            : $"Moved {normalized.Count} folders to {Path.GetFileName(destParentPath)}";
        LogActivity(
            ActivityCategory.Folder,
            ActivityLevel.Info,
            StatusMessage,
            path: destParentPath,
            updateStatus: false);
        return true;
    }

    private FolderTreeNodeViewModel? ResolveTreeNode(FolderTreeNodeViewModel? target)
    {
        if (target is not null)
            return target;

        if (string.IsNullOrEmpty(SelectedTreePath))
            return null;

        return _treeService.FindNodeByPath(GetActiveTreeRoots(), SelectedTreePath);
    }

    private void ApplyPathRemap(string oldPath, string newPath)
    {
        SessionPathUpdater.RemapPath(
            oldPath,
            newPath,
            _sessionState,
            _settings,
            _stagedCopyFolders,
            _nasParentOverrides);
        _lastPcSelectedPath = _sessionState.LastPcSelectedPath;
        _lastNasSelectedPath = _sessionState.LastNasSelectedPath;
        _settingsStore.Save(_settings);
        UpdateStagedCopySummary();
        SaveSessionState();
    }

    private void ApplyPathRemoval(string deletedPath)
    {
        SessionPathUpdater.RemoveUnderPath(
            deletedPath,
            _sessionState,
            _settings,
            _stagedCopyFolders,
            _nasParentOverrides);
        _lastPcSelectedPath = _sessionState.LastPcSelectedPath;
        _lastNasSelectedPath = _sessionState.LastNasSelectedPath;
        _settingsStore.Save(_settings);
        UpdateStagedCopySummary();
        SaveSessionState();
    }

    [RelayCommand]
    private void RefreshFolderTree()
    {
        ClearNasDestinationCache();
        _treeHealthGeneration++;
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
        _ = RefreshNodeAndExpandedDescendantsAsync(node, expandedChildPaths);
    }

    private async Task RefreshNodeAndExpandedDescendantsAsync(
        FolderTreeNodeViewModel node,
        HashSet<string> expandedChildPaths)
    {
        await LoadChildrenAsync(node).ConfigureAwait(true);

        foreach (var child in node.Children)
        {
            if (!expandedChildPaths.Contains(child.FullPath))
                continue;

            child.IsExpanded = true;
            await RefreshNodeAndExpandedDescendantsAsync(child, []).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private void OpenSettings()
    {
        var previousSettings = CloneSettingsForNasCompare(_settings);
        var dlg = new SettingsWindow(_settingsStore, _settings);
        if (dlg.ShowDialog() != true)
            return;

        var nextSettings = dlg.Settings;
        try
        {
            SessionPathUpdater.RemapNasRoots(
                previousSettings,
                nextSettings,
                _sessionState,
                _nasParentOverrides);
        }
        catch
        {
            // Migration must not block applying newly saved settings.
        }

        _settings = nextSettings;
        _lastNasSelectedPath = _sessionState.LastNasSelectedPath;
        _settingsStore.Save(_settings);
        ClearNasDestinationCache();
        SaveSessionState();
        LoadSettingsAndTree();

        if (dlg.SaveWarnings.Count > 0)
        {
            MessageBox.Show(
                string.Join(Environment.NewLine, dlg.SaveWarnings),
                "Path warnings",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        if (_selectedFolderPath is not null)
            _ = SelectFolderAsync(_selectedFolderPath);
    }

    private static AppSettings CloneSettingsForNasCompare(AppSettings settings) =>
        new()
        {
            NasMoviesPath = settings.NasMoviesPath,
            NasDocumentariesPath = settings.NasDocumentariesPath,
            NasShowsPath = settings.NasShowsPath,
            NasBooksPath = settings.NasBooksPath
        };

    [RelayCommand]
    private async Task ExpandNode(FolderTreeNodeViewModel? node)
    {
        if (node is null || node.IsLoaded) return;
        await LoadChildrenAsync(node).ConfigureAwait(true);
        node.IsExpanded = true;
    }

    public void LoadChildren(FolderTreeNodeViewModel node) => _ = LoadChildrenAsync(node);

    private int BeginLoadChildren(string path)
    {
        var generation = _loadChildrenGenerations.TryGetValue(path, out var current) ? current + 1 : 1;
        _loadChildrenGenerations[path] = generation;
        return generation;
    }

    private bool IsCurrentLoadChildren(string path, int generation) =>
        _loadChildrenGenerations.TryGetValue(path, out var current) && current == generation;

    private async Task LoadChildrenAsync(FolderTreeNodeViewModel node)
    {
        if (!Directory.Exists(node.FullPath))
            return;

        var path = node.FullPath;
        var generation = BeginLoadChildren(path);
        var search = TreeSearchText.Trim();

        List<TreeChildEntry> entries;
        try
        {
            entries = await Task.Run(() =>
            {
                var list = new List<TreeChildEntry>();
                foreach (var dir in Directory.GetDirectories(path).OrderBy(d => d))
                {
                    var name = Path.GetFileName(dir);
                    if (!string.IsNullOrWhiteSpace(search)
                        && !name.Contains(search, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var kind = MediaItemDetector.ClassifyPath(dir, _settings);
                    var hasSubdirectories = Directory.GetDirectories(dir).Length > 0;
                    list.Add(new TreeChildEntry(
                        dir,
                        name,
                        kind == MediaSelectionKind.None ? null : kind,
                        hasSubdirectories));
                }

                if (MediaItemDetector.IsMoviesRoot(path, _settings))
                {
                    foreach (var file in MediaItemDetector.GetLooseMovieFiles(path, _settings))
                    {
                        var name = Path.GetFileName(file);
                        if (!string.IsNullOrWhiteSpace(search)
                            && !name.Contains(search, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        list.Add(new TreeChildEntry(
                            file,
                            name,
                            null,
                            false,
                            IsLooseMovieFile: true));
                    }
                }

                return list;
            }).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            return;
        }

        if (!IsCurrentLoadChildren(path, generation))
            return;

        node.Children.Clear();
        foreach (var entry in entries)
        {
            var child = new FolderTreeNodeViewModel(
                entry.Name,
                entry.FullPath,
                selectionKind: entry.SelectionKind,
                isLooseMovieFile: entry.IsLooseMovieFile)
            {
                Parent = node
            };
            if (entry.IsLooseMovieFile)
                child.SetSyncQualityIssues(MediaFolderIssue.LooseMovie);
            ApplyNodeStatus(child, deferHeavyWork: true);
            node.Children.Add(child);
        }

        node.IsLoaded = true;

        if (MediaItemDetector.IsMoviesRoot(path, _settings))
            UpdateDescendantQualityFromChildren(node);

        if (!ShowTransferProgress && IsPcLibraryActive)
            QueueLoadedNodeBadgeRefresh(node, generation, entries);
    }

    private void ApplyNodeStatus(FolderTreeNodeViewModel node, bool deferHeavyWork = false)
    {
        if (node.IsLooseMovieFile)
        {
            node.BadgeText = string.Empty;
            node.StatusToolTip = string.Empty;
            node.SetDownloadBusy(false);
            return;
        }

        var kind = ResolveSelectionKind(node);
        var isBookFolder = IsBookCopyFolder(node.FullPath, _settings);

        if (kind != MediaSelectionKind.None || isBookFolder)
        {
            if (IsPcLibraryActive && !deferHeavyWork)
            {
                _nasParentOverrides.TryGetValue(NormalizeFolderKey(node.FullPath), out var nasParent);
                var comparison = _nasComparisonService.Compare(node.FullPath, _settings, nasParent);
                node.NasStatus = comparison.Status;
                node.BadgeText = comparison.BadgeText;
                node.StatusToolTip = comparison.Message;

                var readiness = _folderReadinessService.ProbeQuick(node.FullPath, _settings);
                node.SetDownloadBusy(readiness.IsBusy, readiness.Message);
            }
            else
            {
                node.BadgeText = string.Empty;
                node.StatusToolTip = string.Empty;
            }
        }
        else
        {
            node.BadgeText = string.Empty;
            node.StatusToolTip = string.Empty;
            if (IsPcLibraryActive && !deferHeavyWork)
            {
                var readiness = _folderReadinessService.ProbeQuick(node.FullPath, _settings);
                node.SetDownloadBusy(readiness.IsBusy, readiness.Message);
            }
        }

        if (!deferHeavyWork && IsPcLibraryActive)
            ApplyFolderQualityStatus(node);
        else
        {
            node.SetSyncQualityIssues(MediaFolderIssue.None);
            node.SetSubtitleQuality(null);
        }
    }

    private void ApplyFolderQualityStatus(FolderTreeNodeViewModel node, bool? hasSubdirectories = null)
    {
        var kind = ResolveSelectionKind(node);

        if (kind is MediaSelectionKind.MovieFolder or MediaSelectionKind.SeasonFolder)
        {
            var syncIssues = _folderHealthService.ScanSyncIssues(node.FullPath, kind, _settings);
            node.SetSyncQualityIssues(syncIssues);
            QueueTreeHealthSubtitleProbe(node, kind);
        }
        else
        {
            node.SetSyncQualityIssues(MediaFolderIssue.None);
            node.SetSubtitleQuality(null);
        }

        if (ShouldScanDescendantQuality(node, kind, hasSubdirectories))
            QueueContainerDescendantHealthScan(node);
    }

    private void QueueLoadedNodeBadgeRefresh(
        FolderTreeNodeViewModel parent,
        int loadGeneration,
        IReadOnlyList<TreeChildEntry> entries)
    {
        var healthGeneration = _treeHealthGeneration;
        _ = ApplyLoadedChildrenStatusAsync(parent, entries, loadGeneration, healthGeneration);
    }

    private async Task ApplyLoadedChildrenStatusAsync(
        FolderTreeNodeViewModel parent,
        IReadOnlyList<TreeChildEntry> entries,
        int loadGeneration,
        int healthGeneration)
    {
        var path = parent.FullPath;

        var results = await Task.Run(() =>
            entries.Select(entry =>
            {
                var kind = entry.SelectionKind ?? MediaSelectionKind.None;
                NasComparisonResult? comparison = null;
                var syncIssues = MediaFolderIssue.None;
                MediaFolderReadinessResult readiness = MediaFolderReadinessResult.Ready;
                var isBookFolder = IsBookCopyFolder(entry.FullPath, _settings);

                if (kind != MediaSelectionKind.None || isBookFolder)
                {
                    _nasParentOverrides.TryGetValue(NormalizeFolderKey(entry.FullPath), out var nasParent);
                    comparison = _nasComparisonService.Compare(entry.FullPath, _settings, nasParent);
                }

                if (!entry.IsLooseMovieFile)
                    readiness = _folderReadinessService.ProbeQuick(entry.FullPath, _settings);

                if (kind is MediaSelectionKind.MovieFolder or MediaSelectionKind.SeasonFolder)
                    syncIssues = _folderHealthService.ScanSyncIssues(entry.FullPath, kind, _settings);

                return (entry.FullPath, comparison, syncIssues, kind, entry.HasSubdirectories, readiness);
            }).ToList()).ConfigureAwait(false);

        if (!IsCurrentLoadChildren(path, loadGeneration) || healthGeneration != _treeHealthGeneration)
            return;

        await Application.Current.Dispatcher.InvokeAsync(() =>
        {
            if (!IsPcLibraryActive)
                return;

            foreach (var (fullPath, comparison, syncIssues, kind, hasSubdirectories, readiness) in results)
            {
                var child = parent.Children.FirstOrDefault(c =>
                    string.Equals(c.FullPath, fullPath, StringComparison.OrdinalIgnoreCase));
                if (child is null)
                    continue;

                if (comparison is not null)
                {
                    child.NasStatus = comparison.Status;
                    child.BadgeText = comparison.BadgeText;
                    child.StatusToolTip = comparison.Message;
                }

                child.SetDownloadBusy(readiness.IsBusy, readiness.Message);
                child.SetSyncQualityIssues(syncIssues);

                if (kind is MediaSelectionKind.MovieFolder or MediaSelectionKind.SeasonFolder)
                    QueueTreeHealthSubtitleProbe(child, kind);

                if (ShouldScanDescendantQuality(child, kind, hasSubdirectories))
                    QueueContainerDescendantHealthScan(child);
            }

            UpdateDescendantQualityFromChildren(parent);
        });
    }

    private bool ShouldScanDescendantQuality(
        FolderTreeNodeViewModel node,
        MediaSelectionKind kind,
        bool? hasSubdirectories = null) =>
        !node.IsSyntheticRoot
        && !MediaItemDetector.IsUnderBooksRoot(node.FullPath, _settings)
        && (kind is MediaSelectionKind.None or MediaSelectionKind.ShowFolder
            || (hasSubdirectories ?? Directory.GetDirectories(node.FullPath).Length > 0));

    private void UpdateDescendantQualityFromChildren(FolderTreeNodeViewModel container)
    {
        if (container.IsSyntheticRoot || container.Children.Count == 0)
            return;

        var aggregated = MediaFolderIssue.None;
        foreach (var child in container.Children)
            aggregated |= child.GetTotalQualityIssues();

        container.SetDescendantQualityIssues(aggregated);
        PropagateQualityToAncestors(container);
    }

    private void PropagateQualityToAncestors(FolderTreeNodeViewModel node)
    {
        var parent = node.Parent;
        if (parent is null || parent.IsSyntheticRoot)
            return;

        UpdateDescendantQualityFromChildren(parent);
    }

    private void QueueContainerDescendantHealthScan(FolderTreeNodeViewModel node)
    {
        if (node.IsSyntheticRoot)
            return;

        var generation = _treeHealthGeneration;
        var path = node.FullPath;
        _ = ScanContainerDescendantsAsync(node, path, generation);
    }

    private async Task ScanContainerDescendantsAsync(
        FolderTreeNodeViewModel node,
        string path,
        int generation)
    {
        try
        {
            var issues = await _folderHealthService
                .ScanDescendantIssuesAsync(path, _settings)
                .ConfigureAwait(false);

            if (generation != _treeHealthGeneration)
                return;

            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                var fromChildren = MediaFolderIssue.None;
                foreach (var child in node.Children)
                    fromChildren |= child.GetTotalQualityIssues();

                node.SetDescendantQualityIssues(fromChildren | issues);
                PropagateQualityToAncestors(node);
            });
        }
        catch (OperationCanceledException) { }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private MediaSelectionKind ResolveSelectionKind(FolderTreeNodeViewModel node) =>
        node.SelectionKind ?? MediaItemDetector.ClassifyPath(node.FullPath, _settings);

    private void QueueTreeHealthSubtitleProbe(FolderTreeNodeViewModel node, MediaSelectionKind kind)
    {
        if (kind is not MediaSelectionKind.MovieFolder and not MediaSelectionKind.SeasonFolder)
        {
            node.SetSubtitleQuality(null);
            return;
        }

        node.SetSubtitleQuality(null);
        var generation = _treeHealthGeneration;
        var path = node.FullPath;
        _ = ProbeTreeNodeSubtitlesAsync(node, path, kind, generation);
    }

    private async Task ProbeTreeNodeSubtitlesAsync(
        FolderTreeNodeViewModel node,
        string path,
        MediaSelectionKind kind,
        int generation)
    {
        try
        {
            var anyMissing = await _folderHealthService
                .AnyMissingSubtitlesAsync(path, kind, _settings)
                .ConfigureAwait(false);
            var anyMisplaced = await _folderHealthService
                .AnyMisplacedSubtitlesAsync(path, kind, _settings)
                .ConfigureAwait(false);

            if (generation != _treeHealthGeneration)
                return;

            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                node.SetSubtitleQuality(anyMissing, anyMisplaced);
                PropagateQualityToAncestors(node);
            });
        }
        catch (OperationCanceledException) { }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private CancellationToken BeginSubtitleProbe()
    {
        _subtitleProbeCts?.Cancel();
        _subtitleProbeCts?.Dispose();
        _subtitleProbeCts = new CancellationTokenSource();
        return _subtitleProbeCts.Token;
    }

    private void QueueSubtitleProbe(string videoPath, Action<bool, bool> setSubtitleState)
    {
        var ct = BeginSubtitleProbe();
        _ = ProbeSingleSubtitleAsync(videoPath, setSubtitleState, ct);
    }

    private void QueueSubtitleProbeForRows(IReadOnlyList<(string Path, Action<bool, bool> SetSubtitleState)> rows)
    {
        if (rows.Count == 0)
            return;

        var ct = BeginSubtitleProbe();
        _ = ProbeSubtitleBatchAsync(rows, ct);
    }

    private async Task ProbeSingleSubtitleAsync(string videoPath, Action<bool, bool> setSubtitleState, CancellationToken ct)
    {
        try
        {
            var status = await ProbeSubtitleStatusAsync(videoPath, ct).ConfigureAwait(false);
            if (!ct.IsCancellationRequested)
                await Application.Current.Dispatcher.InvokeAsync(() => setSubtitleState(status.Has, status.Misplaced));
        }
        catch (OperationCanceledException) { }
    }

    private async Task ProbeSubtitleBatchAsync(IReadOnlyList<(string Path, Action<bool, bool> SetSubtitleState)> rows, CancellationToken ct)
    {
        using var sem = new SemaphoreSlim(4);
        try
        {
            var tasks = rows.Select(async row =>
            {
                await sem.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    var status = await ProbeSubtitleStatusAsync(row.Path, ct).ConfigureAwait(false);
                    if (!ct.IsCancellationRequested)
                        await Application.Current.Dispatcher.InvokeAsync(() =>
                            row.SetSubtitleState(status.Has, status.Misplaced));
                }
                finally
                {
                    sem.Release();
                }
            });

            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }
    }

    private async Task<(bool Has, bool Misplaced)> ProbeSubtitleStatusAsync(string videoPath, CancellationToken ct)
    {
        var misplaced = SubtitleSidecarLocator.HasMisplacedSubtitles(videoPath, _settings);
        if (MediaItemDetector.HasExternalSubtitles(videoPath, _settings))
            return (true, misplaced);

        var hasEmbedded = await SubtitleDetector.HasEmbeddedSubtitlesAsync(videoPath, ct).ConfigureAwait(false);
        return (hasEmbedded, misplaced);
    }

    private void ApplySubtitleStatus(string videoPath, bool has, bool misplaced)
    {
        if (ShowMoviePanel)
        {
            var primary = _selectedFolderPath is null
                ? null
                : MediaItemDetector.GetPrimaryVideoFile(_selectedFolderPath, _settings);
            if (primary is not null && string.Equals(primary, videoPath, StringComparison.OrdinalIgnoreCase))
            {
                MissingSubtitlesWarning = !has && !MissingSubtitlesIgnored;
                MisplacedSubtitlesWarning = misplaced;
            }
        }

        var episodeRow = EpisodeRows.FirstOrDefault(r =>
            string.Equals(r.SourcePath, videoPath, StringComparison.OrdinalIgnoreCase));
        episodeRow?.SetHasSubtitles(has);
        episodeRow?.SetHasMisplacedSubtitles(misplaced);

        var movieRow = MovieFileRows.FirstOrDefault(r =>
            string.Equals(r.SourcePath, videoPath, StringComparison.OrdinalIgnoreCase));
        movieRow?.SetHasSubtitles(has);
        movieRow?.SetHasMisplacedSubtitles(misplaced);
    }
}
