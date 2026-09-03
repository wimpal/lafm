using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using Lafm.Core.Naming;
using Lafm.Core.Parsing;

namespace Lafm.App.ViewModels;

public sealed partial class EpisodeRowViewModel : ObservableObject
{
    public string SourcePath { get; }
    public string OriginalFileName { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SubtitlesBadge))]
    [NotifyPropertyChangedFor(nameof(ShowMissingSubtitlesActions))]
    private bool? _hasSubtitles;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SubtitlesBadge))]
    [NotifyPropertyChangedFor(nameof(ShowMissingSubtitlesActions))]
    private bool? _hasMisplacedSubtitles;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SubtitlesBadge))]
    [NotifyPropertyChangedFor(nameof(ShowMissingSubtitlesActions))]
    [NotifyPropertyChangedFor(nameof(ShowUnignoreSubtitlesAction))]
    private bool _isMissingSubtitlesIgnored;

    public bool ShowMissingSubtitlesActions => HasSubtitles == false && !IsMissingSubtitlesIgnored;

    public bool ShowUnignoreSubtitlesAction => IsMissingSubtitlesIgnored;

    public string SubtitlesBadge => IsMissingSubtitlesIgnored ? string.Empty
        : HasSubtitles == false ? "No subs"
        : HasMisplacedSubtitles == true ? "Subs in subfolder" : string.Empty;

    private string _showName = string.Empty;
    private NamingProfile _namingProfile = NamingProfile.Default;
    private int? _folderSeasonNumber;
    private bool _suppressTitleUpdate;

    [ObservableProperty]
    private bool _isEpisodeTitleManual;

    [ObservableProperty]
    private string _episodeTitle = string.Empty;

    partial void OnEpisodeTitleChanged(string value)
    {
        if (!_suppressTitleUpdate)
            IsEpisodeTitleManual = true;
        RefreshPreview(_showName);
    }

    public void SetShowName(string showName, NamingProfile? namingProfile = null)
    {
        _showName = showName;
        if (namingProfile is not null)
            _namingProfile = namingProfile;
        RefreshPreview(showName);
    }

    public void SetFolderSeasonNumber(int? seasonNumber)
    {
        _folderSeasonNumber = seasonNumber;
        RefreshPreview(_showName);
    }

    [ObservableProperty]
    private bool _isPinned;

    [ObservableProperty]
    private string _previewName = string.Empty;

    public List<Token> Tokens { get; }

    public EpisodeRowViewModel(string sourcePath, List<Token> tokens)
    {
        SourcePath = sourcePath;
        OriginalFileName = Path.GetFileName(sourcePath);
        Tokens = tokens;
    }

    public void SetHasSubtitles(bool hasSubtitles) => HasSubtitles = hasSubtitles;

    public void SetHasMisplacedSubtitles(bool hasMisplacedSubtitles) =>
        HasMisplacedSubtitles = hasMisplacedSubtitles;

    public void SetMissingSubtitlesIgnored(bool ignored) => IsMissingSubtitlesIgnored = ignored;

    public void ApplyInferredEpisodeTitle(string? title)
    {
        if (IsEpisodeTitleManual || IsPinned)
            return;

        _suppressTitleUpdate = true;
        EpisodeTitle = title ?? string.Empty;
        _suppressTitleUpdate = false;
    }

    public void ClearEpisodeTitle()
    {
        IsEpisodeTitleManual = false;
        _suppressTitleUpdate = true;
        EpisodeTitle = string.Empty;
        _suppressTitleUpdate = false;
        RefreshPreview(_showName);
    }

    public void RefreshPreview(string showName)
    {
        var code = TvNamingBuilder.TryParseEpisodeCode(OriginalFileName, _folderSeasonNumber);
        if (code is null)
        {
            PreviewName = OriginalFileName;
            return;
        }

        var ext = Path.GetExtension(OriginalFileName);
        PreviewName = TvNamingBuilder.BuildEpisodeFileName(
            showName, code, ext,
            string.IsNullOrWhiteSpace(EpisodeTitle) ? null : EpisodeTitle,
            _namingProfile);
    }

    public void ApplyExcludeFromReference(IEnumerable<Token> referenceTokens)
    {
        if (IsPinned) return;

        var refMap = referenceTokens
            .GroupBy(t => t.Text, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var token in Tokens)
        {
            if (refMap.TryGetValue(token.Text, out var refToken))
                token.IsExcluded = refToken.IsExcluded;
        }
    }
}
