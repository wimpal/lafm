using System.Text.RegularExpressions;
using Lafm.Core.Settings;

namespace Lafm.Core.Media;

public enum MediaSelectionKind
{
    None,
    MovieFolder,
    ShowFolder,
    SeasonFolder
}

public static partial class MediaItemDetector
{
    public static bool IsVideoFile(string path, AppSettings settings) =>
        settings.VideoExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static bool IsSidecarFile(string path, AppSettings settings) =>
        settings.SidecarExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static bool IsSubtitleSidecarFile(string path, AppSettings settings)
    {
        var ext = Path.GetExtension(path);
        return settings.SidecarExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase)
            && !string.Equals(ext, ".nfo", StringComparison.OrdinalIgnoreCase);
    }

    public static bool HasExternalSubtitles(string videoPath, AppSettings settings) =>
        SubtitleSidecarLocator.HasColocatedSubtitles(videoPath, settings)
        || SubtitleSidecarLocator.HasSubfolderSubtitles(videoPath, settings);

    public static MediaSelectionKind ClassifyPath(string fullPath, AppSettings settings)
    {
        if (!Directory.Exists(fullPath))
            return MediaSelectionKind.None;

        var normalized = NormalizeRoot(fullPath);

        foreach (var moviesRoot in GetMoviesRoots(settings))
        {
            if (normalized.StartsWith(moviesRoot, StringComparison.OrdinalIgnoreCase)
                && Directory.GetFiles(fullPath).Any(f => IsVideoFile(f, settings)))
            {
                return MediaSelectionKind.MovieFolder;
            }
        }

        foreach (var seriesRoot in GetSeriesRoots(settings))
        {
            if (!normalized.StartsWith(seriesRoot, StringComparison.OrdinalIgnoreCase))
                continue;

            if (HasEpisodeVideos(fullPath, settings) || IsFlatSeasonFolder(fullPath, settings))
                return MediaSelectionKind.SeasonFolder;

            if (!string.Equals(normalized, seriesRoot, StringComparison.OrdinalIgnoreCase)
                && (IsDirectChildOfSeriesRoot(normalized, seriesRoot)
                    || HasSeasonSubfolders(fullPath, settings)))
            {
                return MediaSelectionKind.ShowFolder;
            }
        }

        return MediaSelectionKind.None;
    }

    public static IEnumerable<string> GetMoviesRoots(AppSettings settings)
    {
        if (TryNormalizeRoot(settings.PcMoviesPath, out var pc))
            yield return pc;
        if (TryNormalizeRoot(settings.PcDocumentariesPath, out var pcDocs))
            yield return pcDocs;
        if (TryNormalizeRoot(settings.NasMoviesPath, out var nas))
            yield return nas;
        if (TryNormalizeRoot(settings.NasDocumentariesPath, out var nasDocs))
            yield return nasDocs;
    }

    public static bool IsMoviesRoot(string path, AppSettings settings) =>
        GetMoviesRoots(settings).Any(root =>
            string.Equals(NormalizeRoot(path), root, StringComparison.OrdinalIgnoreCase));

    public static bool IsLooseMovieFile(string path, AppSettings settings)
    {
        if (!File.Exists(path) || !IsVideoFile(path, settings) || IsSupplementaryVideoFile(path))
            return false;

        var parent = Directory.GetParent(path)?.FullName;
        return parent is not null && IsMoviesRoot(parent, settings);
    }

    public static IReadOnlyList<string> GetLooseMovieFiles(string folder, AppSettings settings)
    {
        if (!IsMoviesRoot(folder, settings) || !Directory.Exists(folder))
            return [];

        return Directory.GetFiles(folder)
            .Where(f => IsLooseMovieFile(f, settings))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static IEnumerable<string> GetSeriesRoots(AppSettings settings)
    {
        if (TryNormalizeRoot(settings.PcSeriesPath, out var pc))
            yield return pc;
        if (TryNormalizeRoot(settings.NasShowsPath, out var nas))
            yield return nas;
    }

    private static bool IsDirectChildOfSeriesRoot(string fullPath, string seriesRoot)
    {
        var parent = Directory.GetParent(fullPath)?.FullName;
        return parent is not null
            && string.Equals(NormalizeRoot(parent), seriesRoot, StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasSeasonSubfolders(string folder, AppSettings settings)
    {
        foreach (var dir in Directory.GetDirectories(folder))
        {
            if (ClassifyPath(dir, settings) == MediaSelectionKind.SeasonFolder)
                return true;

            foreach (var sub in Directory.GetDirectories(dir))
            {
                if (ClassifyPath(sub, settings) == MediaSelectionKind.SeasonFolder)
                    return true;
            }
        }

        return false;
    }

    public static bool HasEpisodeVideos(string folder, AppSettings settings) =>
        Directory.GetFiles(folder).Any(f => IsVideoFile(f, settings)
            && Naming.TvNamingBuilder.TryParseEpisodeCode(Path.GetFileName(f)) is not null);

    /// <summary>
    /// A series-library folder with episode videos directly inside it and no season subfolders
    /// (e.g. a single-season show stored as one flat folder).
    /// </summary>
    public static bool IsFlatSeasonFolder(string folder, AppSettings settings)
    {
        if (HasSeasonSubfolders(folder, settings))
            return false;

        var normalized = NormalizeRoot(folder);
        if (!GetSeriesRoots(settings).Any(root =>
                normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(normalized, root, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return GetVideoFiles(folder, settings).Any(f => !IsSupplementaryVideoFile(f));
    }

    public static IReadOnlyList<string> GetVideoFiles(string folder, AppSettings settings) =>
        Directory.GetFiles(folder)
            .Where(f => IsVideoFile(f, settings))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static bool IsSupplementaryVideoFile(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        if (string.IsNullOrWhiteSpace(name))
            return false;

        return name.Contains("sample", StringComparison.OrdinalIgnoreCase)
            || name.Contains("trailer", StringComparison.OrdinalIgnoreCase);
    }

    public static IReadOnlyList<string> GetMovieVideoFiles(string folder, AppSettings settings) =>
        GetVideoFiles(folder, settings)
            .Where(f => !IsSupplementaryVideoFile(f))
            .ToList();

    public static bool IsMovieCollectionFolder(string folder, AppSettings settings) =>
        GetMovieVideoFiles(folder, settings).Count > 1;

    /// <summary>
    /// A movies-root folder that groups movies in subfolders (e.g. franchise box sets) without
    /// having videos directly in the folder itself.
    /// </summary>
    public static bool IsMovieContainerFolder(string folder, AppSettings settings)
    {
        if (!Directory.Exists(folder) || ClassifyPath(folder, settings) != MediaSelectionKind.None)
            return false;

        var normalized = NormalizeRoot(folder);
        if (!GetMoviesRoots(settings).Any(root =>
                normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(normalized, root, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return Directory.GetDirectories(folder).Any(sub => ContainsNestedMovieFolder(sub, settings));
    }

    public static string? GetPrimaryVideoFile(string folder, AppSettings settings)
    {
        var videos = GetMovieVideoFiles(folder, settings)
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.Length)
            .ToList();

        return videos.FirstOrDefault()?.FullName;
    }

    public static string BuildSupplementaryVideoName(string filePath, string newBaseName)
    {
        var ext = Path.GetExtension(filePath);
        var stem = Path.GetFileNameWithoutExtension(filePath);
        var marker = stem.Contains("sample", StringComparison.OrdinalIgnoreCase) ? "sample"
            : stem.Contains("trailer", StringComparison.OrdinalIgnoreCase) ? "trailer"
            : null;

        if (marker is null)
            return newBaseName + ext;

        var baseYearMatch = YearSuffixRegex().Match(newBaseName);
        if (baseYearMatch.Success)
        {
            var title = newBaseName[..baseYearMatch.Index].TrimEnd();
            return $"{title} {marker} ({baseYearMatch.Groups[1].Value}){ext}";
        }

        var fileYearMatch = YearSuffixRegex().Match(stem);
        var yearSuffix = fileYearMatch.Success ? $" ({fileYearMatch.Groups[1].Value})" : string.Empty;
        return $"{newBaseName} {marker}{yearSuffix}{ext}";
    }

    [GeneratedRegex(@"\((\d{4})\)$")]
    private static partial Regex YearSuffixRegex();

    private static bool ContainsNestedMovieFolder(string folder, AppSettings settings)
    {
        if (ClassifyPath(folder, settings) == MediaSelectionKind.MovieFolder)
            return true;

        return Directory.GetDirectories(folder).Any(sub => ContainsNestedMovieFolder(sub, settings));
    }

    private static bool TryNormalizeRoot(string path, out string normalized)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            normalized = string.Empty;
            return false;
        }

        normalized = NormalizeRoot(path);
        return true;
    }

    private static string NormalizeRoot(string path) =>
        Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
}
