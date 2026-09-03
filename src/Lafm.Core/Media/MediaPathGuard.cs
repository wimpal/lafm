using Lafm.Core.Settings;

namespace Lafm.Core.Media;

public static class MediaPathGuard
{
    public static string Normalize(string path) =>
        Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

    public static bool IsConfiguredRoot(string path, AppSettings settings) =>
        GetAllConfiguredRoots(settings).Any(root =>
            string.Equals(Normalize(path), root, StringComparison.OrdinalIgnoreCase));

    public static bool IsUnderMediaRoot(string path, AppSettings settings)
    {
        var normalized = Normalize(path);
        return GetAllConfiguredRoots(settings).Any(root => IsUnderOrEqualRoot(normalized, root));
    }

    public static bool IsUnderOrEqualRoot(string path, string root)
    {
        var normalizedPath = Normalize(path);
        var normalizedRoot = Normalize(root);
        if (string.Equals(normalizedPath, normalizedRoot, StringComparison.OrdinalIgnoreCase))
            return true;

        return normalizedPath.StartsWith(normalizedRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || normalizedPath.StartsWith(normalizedRoot + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsDescendantOf(string path, string ancestor)
    {
        var normalizedPath = Normalize(path);
        var normalizedAncestor = Normalize(ancestor);
        if (string.Equals(normalizedPath, normalizedAncestor, StringComparison.OrdinalIgnoreCase))
            return false;

        return IsUnderOrEqualRoot(normalizedPath, normalizedAncestor);
    }

    public static string? FindContainingRoot(string path, AppSettings settings)
    {
        var normalized = Normalize(path);
        string? best = null;
        foreach (var root in GetAllConfiguredRoots(settings))
        {
            if (!IsUnderOrEqualRoot(normalized, root))
                continue;

            if (best is null || root.Length > best.Length)
                best = root;
        }

        return best;
    }

    public static bool IsValidMove(string sourcePath, string destParentPath, AppSettings settings, out string? error)
    {
        error = null;

        if (!Directory.Exists(sourcePath))
        {
            error = "Source folder does not exist.";
            return false;
        }

        if (IsConfiguredRoot(sourcePath, settings))
        {
            error = "Cannot move a library root folder.";
            return false;
        }

        if (!Directory.Exists(destParentPath))
        {
            error = "Destination folder does not exist.";
            return false;
        }

        if (!IsUnderMediaRoot(destParentPath, settings))
        {
            error = "Destination is outside the media library.";
            return false;
        }

        var sourceRoot = FindContainingRoot(sourcePath, settings);
        var destRoot = FindContainingRoot(destParentPath, settings);
        if (sourceRoot is null || destRoot is null || !string.Equals(sourceRoot, destRoot, StringComparison.OrdinalIgnoreCase))
        {
            error = "Cannot move folders between different library roots.";
            return false;
        }

        if (string.Equals(Normalize(sourcePath), Normalize(destParentPath), StringComparison.OrdinalIgnoreCase))
        {
            error = "Cannot move a folder into itself.";
            return false;
        }

        if (IsDescendantOf(destParentPath, sourcePath))
        {
            error = "Cannot move a folder into one of its descendants.";
            return false;
        }

        return true;
    }

    public static bool IsWritableDirectory(string path)
    {
        if (!Directory.Exists(path))
            return false;

        try
        {
            var test = Path.Combine(path, $".lafm-write-test-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(test, "test");
            File.Delete(test);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static bool IsNasPath(string path, AppSettings settings)
    {
        var normalized = Normalize(path);
        foreach (var root in new[] { settings.NasMoviesPath, settings.NasDocumentariesPath, settings.NasShowsPath, settings.NasBooksPath })
        {
            if (string.IsNullOrWhiteSpace(root))
                continue;

            if (IsUnderOrEqualRoot(normalized, root))
                return true;
        }

        return false;
    }

    public static IEnumerable<string> GetAllConfiguredRoots(AppSettings settings)
    {
        foreach (var root in MediaItemDetector.GetMoviesRoots(settings))
            yield return root;
        foreach (var root in MediaItemDetector.GetSeriesRoots(settings))
            yield return root;
        foreach (var root in MediaItemDetector.GetBooksRoots(settings))
            yield return root;
    }
}
