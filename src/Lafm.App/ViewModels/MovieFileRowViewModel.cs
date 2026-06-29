using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using Lafm.Core.Naming;
using Lafm.Core.Parsing;

namespace Lafm.App.ViewModels;

public sealed partial class MovieFileRowViewModel : ObservableObject
{
    public string SourcePath { get; }
    public string OriginalFileName { get; }
    public List<Token> Tokens { get; }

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

    private NamingProfile _namingProfile = NamingProfile.Default;
    private bool _suppressPreviewUpdate;
    private string _manualPreviewStem = string.Empty;

    [ObservableProperty]
    private bool _isPinned;

    [ObservableProperty]
    private bool _isPreviewManual;

    [ObservableProperty]
    private string? _yearOverride;

    [ObservableProperty]
    private string _previewName = string.Empty;

    [ObservableProperty]
    private bool _missingYearWarning;

    public MovieFileRowViewModel(string sourcePath, List<Token> tokens)
    {
        SourcePath = sourcePath;
        OriginalFileName = Path.GetFileName(sourcePath);
        Tokens = tokens;
    }

    public void SetHasSubtitles(bool hasSubtitles) => HasSubtitles = hasSubtitles;

    public void SetHasMisplacedSubtitles(bool hasMisplacedSubtitles) =>
        HasMisplacedSubtitles = hasMisplacedSubtitles;

    public void SetMissingSubtitlesIgnored(bool ignored) => IsMissingSubtitlesIgnored = ignored;

    public void SetNamingProfile(NamingProfile profile)
    {
        _namingProfile = profile;
        RefreshPreview();
    }

    partial void OnYearOverrideChanged(string? value) => RefreshPreview();

    partial void OnPreviewNameChanged(string value)
    {
        if (_suppressPreviewUpdate)
            return;

        IsPreviewManual = true;
        _manualPreviewStem = MovieNamingBuilder.StripYearSuffixes(Path.GetFileNameWithoutExtension(value));
        MissingYearWarning = !HasYearInPreview(value);
    }

    public void ResetPreviewFromTokens()
    {
        IsPreviewManual = false;
        _manualPreviewStem = string.Empty;
        RefreshPreview();
    }

    public void RefreshPreview()
    {
        var ext = Path.GetExtension(OriginalFileName);

        if (IsPreviewManual)
        {
            if (!MovieNamingBuilder.TryParseYearInput(YearOverride, out var overrideYear))
                return;

            MissingYearWarning = overrideYear is null;
            _suppressPreviewUpdate = true;
            PreviewName = MovieNamingBuilder.ApplyYearOverride(_manualPreviewStem, overrideYear, _namingProfile) + ext;
            _suppressPreviewUpdate = false;
            return;
        }

        int? yearForBuild = MovieNamingBuilder.TryParseYearInput(YearOverride, out var parsedYear)
            ? parsedYear
            : null;
        var result = MovieNamingBuilder.Build(Tokens, yearForBuild, _namingProfile);
        MissingYearWarning = result.MissingYearWarning;
        _suppressPreviewUpdate = true;
        PreviewName = PathSanitizer.CapitalizeFirstLetter(result.BaseName) + ext;
        _suppressPreviewUpdate = false;
    }

    public void ApplyExcludeFromReference(IEnumerable<Token> referenceTokens)
    {
        if (IsPinned)
            return;

        var refMap = referenceTokens
            .GroupBy(t => t.Text, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var token in Tokens)
        {
            if (refMap.TryGetValue(token.Text, out var refToken))
                token.IsExcluded = refToken.IsExcluded;
        }
    }

    private static bool HasYearInPreview(string previewName)
    {
        var stem = Path.GetFileNameWithoutExtension(previewName);
        return stem.Contains('(') && stem.Contains(')');
    }
}
