using Lafm.Core.Settings;

namespace Lafm.Core.Media;

public enum MediaSelectionKind
{
    None,
    MovieFolder,
    ShowFolder,
    SeasonFolder
}

public static class MediaItemDetector
{
    public static bool IsVideoFile(string path, AppSettings settings) =>
        settings.VideoExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static bool IsSidecarFile(string path, AppSettings settings) =>
        settings.SidecarExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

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

            if (HasEpisodeVideos(fullPath, settings))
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
        if (TryNormalizeRoot(settings.NasMoviesPath, out var nas))
            yield return nas;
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

    public static IReadOnlyList<string> GetVideoFiles(string folder, AppSettings settings) =>
        Directory.GetFiles(folder)
            .Where(f => IsVideoFile(f, settings))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static bool IsMovieCollectionFolder(string folder, AppSettings settings) =>
        GetVideoFiles(folder, settings).Count > 1;

    public static string? GetPrimaryVideoFile(string folder, AppSettings settings)
    {
        var videos = GetVideoFiles(folder, settings)
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.Length)
            .ToList();

        return videos.FirstOrDefault()?.FullName;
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
