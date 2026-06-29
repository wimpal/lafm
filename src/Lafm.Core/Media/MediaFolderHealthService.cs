using Lafm.Core.Naming;
using Lafm.Core.Parsing;
using Lafm.Core.Settings;

namespace Lafm.Core.Media;

public sealed class MediaFolderHealthService
{
    public MediaFolderIssue ScanSyncIssues(string folderPath, MediaSelectionKind kind, AppSettings settings)
    {
        if (kind != MediaSelectionKind.MovieFolder)
            return MediaFolderIssue.None;

        return ScanMovieYearIssues(folderPath, settings);
    }

    public async Task<bool> AnyMissingSubtitlesAsync(
        string folderPath,
        MediaSelectionKind kind,
        AppSettings settings,
        CancellationToken cancellationToken = default)
    {
        if (SubtitleIgnoreService.IsPathIgnored(folderPath, settings))
            return false;

        var videos = GetVideosForSubtitleCheck(folderPath, kind, settings);
        if (videos.Count == 0)
            return false;

        foreach (var video in videos)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (SubtitleIgnoreService.IsVideoIgnored(video, settings))
                continue;

            if (!await SubtitleDetector.HasSubtitlesAsync(video, settings, cancellationToken).ConfigureAwait(false))
                return true;
        }

        return false;
    }

    public async Task<bool> AnyMisplacedSubtitlesAsync(
        string folderPath,
        MediaSelectionKind kind,
        AppSettings settings,
        CancellationToken cancellationToken = default)
    {
        var videos = GetVideosForSubtitleCheck(folderPath, kind, settings);
        if (videos.Count == 0)
            return false;

        foreach (var video in videos)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (SubtitleSidecarLocator.HasMisplacedSubtitles(video, settings))
                return true;
        }

        return false;
    }

    public static string FormatIssueTooltip(MediaFolderIssue issues)
    {
        if (issues == MediaFolderIssue.None)
            return string.Empty;

        var parts = new List<string>();
        if (issues.HasFlag(MediaFolderIssue.MissingYear))
            parts.Add("Missing year");
        if (issues.HasFlag(MediaFolderIssue.MissingSubtitles))
            parts.Add("Missing subtitles");
        if (issues.HasFlag(MediaFolderIssue.MisplacedSubtitles))
            parts.Add("Subtitles in subfolder");
        if (issues.HasFlag(MediaFolderIssue.LooseMovie))
            parts.Add("Movie not in folder");

        return string.Join(" · ", parts);
    }

    public static string FormatCombinedTooltip(MediaFolderIssue ownIssues, MediaFolderIssue descendantIssues)
    {
        var parts = new List<string>();
        if (ownIssues != MediaFolderIssue.None)
            parts.Add(FormatIssueTooltip(ownIssues));
        if (descendantIssues != MediaFolderIssue.None)
            parts.Add($"Subfolders: {FormatIssueTooltip(descendantIssues)}");

        return string.Join("\n", parts);
    }

    public static IEnumerable<(string Path, MediaSelectionKind Kind)> EnumerateDescendantMediaFolders(
        string containerPath,
        AppSettings settings)
    {
        if (!Directory.Exists(containerPath))
            yield break;

        foreach (var dir in Directory.GetDirectories(containerPath))
        {
            foreach (var item in WalkMediaFolders(dir, settings))
                yield return item;
        }
    }

    public MediaFolderIssue ScanDescendantSyncIssues(string containerPath, AppSettings settings)
    {
        var issues = MediaFolderIssue.None;
        foreach (var (path, kind) in EnumerateDescendantMediaFolders(containerPath, settings))
            issues |= ScanSyncIssues(path, kind, settings);

        return issues;
    }

    public async Task<MediaFolderIssue> ScanDescendantIssuesAsync(
        string containerPath,
        AppSettings settings,
        CancellationToken cancellationToken = default)
    {
        var issues = MediaFolderIssue.None;
        foreach (var (path, kind) in EnumerateDescendantMediaFolders(containerPath, settings))
        {
            cancellationToken.ThrowIfCancellationRequested();
            issues |= ScanSyncIssues(path, kind, settings);
            if (await AnyMissingSubtitlesAsync(path, kind, settings, cancellationToken).ConfigureAwait(false))
                issues |= MediaFolderIssue.MissingSubtitles;
            if (await AnyMisplacedSubtitlesAsync(path, kind, settings, cancellationToken).ConfigureAwait(false))
                issues |= MediaFolderIssue.MisplacedSubtitles;
        }

        return issues;
    }

    private static IEnumerable<(string Path, MediaSelectionKind Kind)> WalkMediaFolders(
        string dir,
        AppSettings settings)
    {
        var kind = MediaItemDetector.ClassifyPath(dir, settings);
        if (kind is MediaSelectionKind.MovieFolder or MediaSelectionKind.SeasonFolder)
        {
            yield return (dir, kind);
            yield break;
        }

        foreach (var sub in Directory.GetDirectories(dir))
        {
            foreach (var item in WalkMediaFolders(sub, settings))
                yield return item;
        }
    }

    private static MediaFolderIssue ScanMovieYearIssues(string folderPath, AppSettings settings)
    {
        var folderHasYear = HasYearInText(Path.GetFileName(folderPath));
        var videos = MediaItemDetector.GetMovieVideoFiles(folderPath, settings);
        if (videos.Count == 0)
            return MediaFolderIssue.None;

        var anyMissingYear = videos.Any(video =>
            !folderHasYear && !HasYearInText(Path.GetFileNameWithoutExtension(video)));

        return anyMissingYear ? MediaFolderIssue.MissingYear : MediaFolderIssue.None;
    }

    private static bool HasYearInText(string text)
    {
        var tokens = FilenameTokenizer.Tokenize(text);
        return FilenameTokenizer.GetYearFromTokens(tokens) is not null;
    }

    private static IReadOnlyList<string> GetVideosForSubtitleCheck(
        string folderPath,
        MediaSelectionKind kind,
        AppSettings settings)
    {
        return kind switch
        {
            MediaSelectionKind.MovieFolder => MediaItemDetector.GetMovieVideoFiles(folderPath, settings),
            MediaSelectionKind.SeasonFolder => Directory.GetFiles(folderPath)
                .Where(f => MediaItemDetector.IsVideoFile(f, settings)
                    && TvNamingBuilder.TryParseEpisodeCode(Path.GetFileName(f)) is not null)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            _ => []
        };
    }
}
