using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Lafm.Core.Media;
using Lafm.Core.Transfer;

namespace Lafm.App.ViewModels;

public sealed partial class FolderTreeNodeViewModel : ObservableObject
{
    public string Name { get; }
    public string FullPath { get; }
    public bool IsSyntheticRoot { get; }
    public bool IsLooseMovieFile { get; }
    public MediaSelectionKind? SelectionKind { get; }
    public FolderTreeNodeViewModel? Parent { get; set; }

    public ObservableCollection<FolderTreeNodeViewModel> Children { get; } = [];

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isLoaded;

    [ObservableProperty]
    private bool _isMultiSelected;

    [ObservableProperty]
    private NasComparisonStatus _nasStatus = NasComparisonStatus.Unknown;

    [ObservableProperty]
    private string _badgeText = string.Empty;

    [ObservableProperty]
    private string _statusToolTip = string.Empty;

    [ObservableProperty]
    private bool _hasQualityWarning;

    [ObservableProperty]
    private string _qualityWarningToolTip = string.Empty;

    [ObservableProperty]
    private bool _isDownloadBusy;

    [ObservableProperty]
    private string _busyBadgeText = string.Empty;

    [ObservableProperty]
    private string _busyToolTip = string.Empty;

    private MediaFolderIssue _syncQualityIssues = MediaFolderIssue.None;
    private MediaFolderIssue _descendantQualityIssues = MediaFolderIssue.None;
    private bool _subtitlesChecked;
    private bool _subtitlesMissing;
    private bool _subtitlesMisplaced;

    public FolderTreeNodeViewModel(string name, string fullPath, bool isSyntheticRoot = false,
        MediaSelectionKind? selectionKind = null, bool isLooseMovieFile = false)
    {
        Name = name;
        FullPath = fullPath;
        IsSyntheticRoot = isSyntheticRoot;
        IsLooseMovieFile = isLooseMovieFile;
        SelectionKind = selectionKind;
    }

    public void SetDownloadBusy(bool isBusy, string? message = null)
    {
        IsDownloadBusy = isBusy;
        BusyBadgeText = isBusy ? "busy" : string.Empty;
        BusyToolTip = isBusy
            ? (string.IsNullOrWhiteSpace(message) ? "Download in progress or files in use." : message)
            : string.Empty;
    }

    public void SetSyncQualityIssues(MediaFolderIssue issues)
    {
        _syncQualityIssues = issues;
        RefreshQualityWarning();
    }

    public void SetSubtitleQuality(bool? anyMissing, bool? anyMisplaced = null)
    {
        if (anyMissing is null)
        {
            _subtitlesChecked = false;
            _subtitlesMissing = false;
            _subtitlesMisplaced = false;
        }
        else
        {
            _subtitlesChecked = true;
            _subtitlesMissing = anyMissing.Value;
            _subtitlesMisplaced = anyMisplaced ?? false;
        }

        RefreshQualityWarning();
    }

    public void SetDescendantQualityIssues(MediaFolderIssue issues)
    {
        _descendantQualityIssues = issues;
        RefreshQualityWarning();
    }

    public MediaFolderIssue GetTotalQualityIssues()
    {
        var own = _syncQualityIssues;
        if (_subtitlesChecked && _subtitlesMissing)
            own |= MediaFolderIssue.MissingSubtitles;
        if (_subtitlesChecked && _subtitlesMisplaced)
            own |= MediaFolderIssue.MisplacedSubtitles;

        return own | _descendantQualityIssues;
    }

    private void RefreshQualityWarning()
    {
        var own = _syncQualityIssues;
        if (_subtitlesChecked && _subtitlesMissing)
            own |= MediaFolderIssue.MissingSubtitles;
        if (_subtitlesChecked && _subtitlesMisplaced)
            own |= MediaFolderIssue.MisplacedSubtitles;

        HasQualityWarning = own != MediaFolderIssue.None || _descendantQualityIssues != MediaFolderIssue.None;
        QualityWarningToolTip = MediaFolderHealthService.FormatCombinedTooltip(own, _descendantQualityIssues);
    }
}
