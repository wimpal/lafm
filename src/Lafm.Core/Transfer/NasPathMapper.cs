using Lafm.Core.Settings;

namespace Lafm.Core.Transfer;

public static class NasPathMapper
{
    public static (string? NasRoot, string RelativePath) MapFromPc(string sourceFolder, AppSettings settings)
    {
        var full = Path.GetFullPath(sourceFolder);
        var moviesPc = Normalize(settings.PcMoviesPath);
        var documentariesPc = Normalize(settings.PcDocumentariesPath);
        var seriesPc = Normalize(settings.PcSeriesPath);
        var booksPc = Normalize(settings.PcBooksPath);

        if (!string.IsNullOrEmpty(moviesPc) && full.StartsWith(moviesPc, StringComparison.OrdinalIgnoreCase))
            return (Normalize(settings.NasMoviesPath), Path.GetRelativePath(moviesPc, full));

        if (!string.IsNullOrEmpty(documentariesPc) && full.StartsWith(documentariesPc, StringComparison.OrdinalIgnoreCase))
            return (Normalize(settings.NasDocumentariesPath), Path.GetRelativePath(documentariesPc, full));

        if (!string.IsNullOrEmpty(seriesPc) && full.StartsWith(seriesPc, StringComparison.OrdinalIgnoreCase))
            return (Normalize(settings.NasShowsPath), Path.GetRelativePath(seriesPc, full));

        if (!string.IsNullOrEmpty(booksPc) && full.StartsWith(booksPc, StringComparison.OrdinalIgnoreCase))
            return (Normalize(settings.NasBooksPath), Path.GetRelativePath(booksPc, full));

        return (null, string.Empty);
    }

    public static string? GetNasRoot(string sourceFolder, AppSettings settings) =>
        MapFromPc(sourceFolder, settings).NasRoot;

    public static string GetDefaultNasDestinationFolder(string sourceJobFolder, AppSettings settings)
    {
        var (root, relative) = MapFromPc(sourceJobFolder, settings);
        if (root is null || string.IsNullOrEmpty(relative))
            return string.Empty;

        return Path.Combine(root, relative);
    }

    public static string GetDefaultNasParentFolder(string sourceJobFolder, AppSettings settings)
    {
        var (root, relative) = MapFromPc(sourceJobFolder, settings);
        if (root is null)
            return string.Empty;

        var parentRelative = Path.GetDirectoryName(relative);
        return string.IsNullOrEmpty(parentRelative) ? root : Path.Combine(root, parentRelative);
    }

    public static string ResolveNasDestinationFolder(
        string sourceJobFolder,
        AppSettings settings,
        string? nasParentOverride)
    {
        if (!string.IsNullOrWhiteSpace(nasParentOverride))
            return Path.Combine(nasParentOverride, Path.GetFileName(sourceJobFolder));

        return GetDefaultNasDestinationFolder(sourceJobFolder, settings);
    }

    public static bool IsUnderNasRoot(string candidatePath, string nasRoot)
    {
        if (string.IsNullOrEmpty(nasRoot))
            return false;

        var candidate = Normalize(candidatePath);
        var root = Normalize(nasRoot);
        return candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalize(string path) =>
        string.IsNullOrWhiteSpace(path)
            ? string.Empty
            : Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
}
