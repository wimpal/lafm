using Lafm.Core.Settings;

namespace Lafm.Core.Media;

public sealed record MediaFolderReadinessResult(
    bool IsBusy,
    string Message,
    string? BusyFileName = null)
{
    public static MediaFolderReadinessResult Ready { get; } = new(false, string.Empty);
}

/// <summary>
/// Detects folders that are still being downloaded or otherwise locked for rename.
/// </summary>
public sealed class MediaFolderReadinessService
{
    private static readonly string[] IncompleteSuffixes =
    [
        ".part",
        ".!qb",
        ".!ut",
        ".crdownload",
        ".aria2",
        ".bc!",
        ".download",
        ".partial"
    ];

    public MediaFolderReadinessResult Probe(string folderPath, AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            return MediaFolderReadinessResult.Ready;

        var incomplete = FindIncompleteDownloadFile(folderPath);
        if (incomplete is not null)
        {
            return new MediaFolderReadinessResult(
                true,
                $"Download in progress — incomplete file present ({Path.GetFileName(incomplete)}).",
                Path.GetFileName(incomplete));
        }

        var locked = FindLockedVideoFile(folderPath, settings);
        if (locked is not null)
        {
            return new MediaFolderReadinessResult(
                true,
                $"Download in progress — “{Path.GetFileName(locked)}” is in use by another program.",
                Path.GetFileName(locked));
        }

        return MediaFolderReadinessResult.Ready;
    }

    /// <summary>
    /// Faster probe for tree badges: incomplete markers first, then at most a few video lock checks.
    /// </summary>
    public MediaFolderReadinessResult ProbeQuick(string folderPath, AppSettings settings, int maxVideosToCheck = 3)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            return MediaFolderReadinessResult.Ready;

        var incomplete = FindIncompleteDownloadFile(folderPath);
        if (incomplete is not null)
        {
            return new MediaFolderReadinessResult(
                true,
                $"Download in progress — incomplete file present ({Path.GetFileName(incomplete)}).",
                Path.GetFileName(incomplete));
        }

        var locked = FindLockedVideoFile(folderPath, settings, maxVideosToCheck);
        if (locked is not null)
        {
            return new MediaFolderReadinessResult(
                true,
                $"Download in progress — “{Path.GetFileName(locked)}” is in use by another program.",
                Path.GetFileName(locked));
        }

        return MediaFolderReadinessResult.Ready;
    }

    public static bool IsIncompleteDownloadFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return false;

        foreach (var suffix in IncompleteSuffixes)
        {
            if (fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static string? FindIncompleteDownloadFile(string folderPath)
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(folderPath))
            {
                if (IsIncompleteDownloadFileName(Path.GetFileName(file)))
                    return file;
            }
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        return null;
    }

    private static string? FindLockedVideoFile(string folderPath, AppSettings settings, int maxVideosToCheck = int.MaxValue)
    {
        IEnumerable<string> videos;
        try
        {
            videos = Directory.EnumerateFiles(folderPath)
                .Where(f => MediaItemDetector.IsVideoFile(f, settings)
                    && !MediaItemDetector.IsSupplementaryVideoFile(f))
                .OrderByDescending(f =>
                {
                    try { return new FileInfo(f).Length; }
                    catch { return 0L; }
                })
                .Take(maxVideosToCheck);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        foreach (var video in videos)
        {
            if (IsFileLocked(video))
                return video;
        }

        return null;
    }

    private static bool IsFileLocked(string path)
    {
        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }
}
