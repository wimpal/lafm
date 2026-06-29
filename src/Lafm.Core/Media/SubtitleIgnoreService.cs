using Lafm.Core.Rename;
using Lafm.Core.Settings;

namespace Lafm.Core.Media;

public static class SubtitleIgnoreService
{
    public static bool IsPathIgnored(string path, AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        var normalized = NormalizePath(path);
        foreach (var ignored in settings.SubtitleMissingIgnorePaths)
        {
            if (string.IsNullOrWhiteSpace(ignored))
                continue;

            var ignoredNormalized = NormalizePath(ignored);
            if (RenamePathOperations.PathsEqualIgnoreCase(normalized, ignoredNormalized))
                return true;

            if (IsDescendantPath(normalized, ignoredNormalized))
                return true;
        }

        return false;
    }

    public static bool IsVideoIgnored(string videoPath, AppSettings settings)
    {
        if (IsPathIgnored(videoPath, settings))
            return true;

        var current = Path.GetDirectoryName(videoPath);
        while (!string.IsNullOrEmpty(current))
        {
            if (IsPathIgnored(current, settings))
                return true;

            current = Path.GetDirectoryName(current);
        }

        return false;
    }

    public static void AddIgnore(string path, AppSettings settings)
    {
        var normalized = NormalizePath(path);
        if (settings.SubtitleMissingIgnorePaths.Any(p =>
                RenamePathOperations.PathsEqualIgnoreCase(NormalizePath(p), normalized)))
        {
            return;
        }

        settings.SubtitleMissingIgnorePaths.Add(normalized);
    }

    public static void RemoveIgnore(string path, AppSettings settings)
    {
        var normalized = NormalizePath(path);
        settings.SubtitleMissingIgnorePaths.RemoveAll(p =>
            RenamePathOperations.PathsEqualIgnoreCase(NormalizePath(p), normalized));
    }

    private static string NormalizePath(string path) =>
        Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

    private static bool IsDescendantPath(string path, string ancestorPath)
    {
        if (!RenamePathOperations.PathsEqualIgnoreCase(path, ancestorPath)
            && !path.StartsWith(ancestorPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            && !path.StartsWith(ancestorPath + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return !RenamePathOperations.PathsEqualIgnoreCase(path, ancestorPath);
    }
}
