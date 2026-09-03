using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.Core.Transfer;

public static class TransferScopeResolver
{
    public static IReadOnlyList<string> ResolveFolders(string sourcePath, AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !Directory.Exists(sourcePath))
            return [];

        var path = Normalize(sourcePath);
        var moviesPc = Normalize(settings.PcMoviesPath);
        var documentariesPc = Normalize(settings.PcDocumentariesPath);
        var seriesPc = Normalize(settings.PcSeriesPath);
        var booksPc = Normalize(settings.PcBooksPath);

        if (!string.IsNullOrEmpty(moviesPc) && PathsEqual(path, moviesPc))
            return ListTopLevelMovieFolders(path, settings);

        if (!string.IsNullOrEmpty(documentariesPc) && PathsEqual(path, documentariesPc))
            return ListDocumentariesRootFolders(documentariesPc, settings);

        if (!string.IsNullOrEmpty(seriesPc) && PathsEqual(path, seriesPc))
            return ListSeasonFoldersUnder(seriesPc, settings);

        if (!string.IsNullOrEmpty(booksPc) && PathsEqual(path, booksPc))
            return ListTopLevelBookFolders(booksPc);

        var kind = MediaItemDetector.ClassifyPath(path, settings);
        if (kind is MediaSelectionKind.MovieFolder or MediaSelectionKind.SeasonFolder)
            return [path];

        if (MediaItemDetector.IsMovieContainerFolder(path, settings))
            return [path];

        if (IsUnderRoot(path, seriesPc) || IsUnderRoot(path, documentariesPc))
        {
            var seasons = ListChildFolders(path, settings, MediaSelectionKind.SeasonFolder);
            if (seasons.Count > 0)
                return seasons;
        }

        return [];
    }

    /// <summary>
    /// Top-level folders for the copy selection dialog: direct movie folders under Movies,
    /// movies and shows under Documentaries, direct show folders under Series, or the
    /// selected folder when already at that level.
    /// </summary>
    public static IReadOnlyList<string> ResolveSelectionCandidates(string sourcePath, AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !Directory.Exists(sourcePath))
            return [];

        var path = Normalize(sourcePath);
        var moviesPc = Normalize(settings.PcMoviesPath);
        var documentariesPc = Normalize(settings.PcDocumentariesPath);
        var seriesPc = Normalize(settings.PcSeriesPath);
        var booksPc = Normalize(settings.PcBooksPath);

        if (!string.IsNullOrEmpty(moviesPc) && PathsEqual(path, moviesPc))
            return ListTopLevelMovieFolders(path, settings);

        if (!string.IsNullOrEmpty(documentariesPc) && PathsEqual(path, documentariesPc))
            return ListTopLevelDocumentariesFolders(path, settings);

        if (!string.IsNullOrEmpty(seriesPc) && PathsEqual(path, seriesPc))
            return ListTopLevelSeriesFolders(path, settings);

        if (!string.IsNullOrEmpty(booksPc) && PathsEqual(path, booksPc))
            return ListTopLevelBookFolders(booksPc);

        if (IsUnderRoot(path, booksPc) && !PathsEqual(path, booksPc))
            return [path];

        var kind = MediaItemDetector.ClassifyPath(path, settings);
        if (kind is MediaSelectionKind.MovieFolder
            or MediaSelectionKind.ShowFolder
            or MediaSelectionKind.SeasonFolder)
        {
            return [path];
        }

        if (MediaItemDetector.IsMovieContainerFolder(path, settings))
            return [path];

        return [];
    }

    public static string GetJobTypeLabel(string folderPath, AppSettings settings)
    {
        var booksPc = Normalize(settings.PcBooksPath);
        if (IsUnderRoot(Normalize(folderPath), booksPc))
            return "book";

        var kind = MediaItemDetector.ClassifyPath(folderPath, settings);
        return kind switch
        {
            MediaSelectionKind.SeasonFolder => "season",
            MediaSelectionKind.ShowFolder => "show",
            _ => "movie"
        };
    }

    private static List<string> ListChildFolders(
        string parentPath,
        AppSettings settings,
        MediaSelectionKind targetKind)
    {
        var result = new List<string>();
        foreach (var dir in Directory.GetDirectories(parentPath))
        {
            if (MediaItemDetector.ClassifyPath(dir, settings) == targetKind)
                result.Add(Normalize(dir));
        }

        return result.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Direct children under Movies: single-movie folders, multi-movie collections, and
    /// container folders whose movies live in subfolders.
    /// </summary>
    private static List<string> ListTopLevelMovieFolders(string moviesRoot, AppSettings settings)
    {
        var result = new List<string>();
        foreach (var dir in Directory.GetDirectories(moviesRoot))
        {
            var kind = MediaItemDetector.ClassifyPath(dir, settings);
            if (kind == MediaSelectionKind.MovieFolder
                || MediaItemDetector.IsMovieContainerFolder(dir, settings))
            {
                result.Add(Normalize(dir));
            }
        }

        return result.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Direct children under Documentaries: film folders, containers, shows, and flat seasons.
    /// </summary>
    private static List<string> ListTopLevelDocumentariesFolders(string docsRoot, AppSettings settings)
    {
        var result = new List<string>();
        foreach (var dir in Directory.GetDirectories(docsRoot))
        {
            var kind = MediaItemDetector.ClassifyPath(dir, settings);
            if (kind is MediaSelectionKind.MovieFolder
                or MediaSelectionKind.ShowFolder
                or MediaSelectionKind.SeasonFolder
                || MediaItemDetector.IsMovieContainerFolder(dir, settings))
            {
                result.Add(Normalize(dir));
            }
        }

        return result.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Copy jobs under Documentaries root: top-level films/containers plus every season folder.
    /// </summary>
    private static List<string> ListDocumentariesRootFolders(string docsRoot, AppSettings settings)
    {
        var result = new List<string>();
        foreach (var dir in Directory.GetDirectories(docsRoot))
        {
            var kind = MediaItemDetector.ClassifyPath(dir, settings);
            if (kind == MediaSelectionKind.MovieFolder
                || MediaItemDetector.IsMovieContainerFolder(dir, settings))
            {
                result.Add(Normalize(dir));
                continue;
            }

            if (kind == MediaSelectionKind.SeasonFolder)
            {
                result.Add(Normalize(dir));
                continue;
            }

            if (kind == MediaSelectionKind.ShowFolder)
            {
                foreach (var sub in Directory.GetDirectories(dir))
                {
                    if (MediaItemDetector.ClassifyPath(sub, settings) == MediaSelectionKind.SeasonFolder)
                        result.Add(Normalize(sub));
                }
            }
        }

        return result.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Direct children under Series: show folders and flat single-season folders (episodes in the root folder).
    /// </summary>
    private static List<string> ListTopLevelSeriesFolders(string seriesRoot, AppSettings settings)
    {
        var result = new List<string>();
        foreach (var dir in Directory.GetDirectories(seriesRoot))
        {
            var kind = MediaItemDetector.ClassifyPath(dir, settings);
            if (kind is MediaSelectionKind.ShowFolder or MediaSelectionKind.SeasonFolder)
                result.Add(Normalize(dir));
        }

        return result.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static List<string> ListTopLevelBookFolders(string booksRoot)
    {
        var result = new List<string>();
        foreach (var dir in Directory.GetDirectories(booksRoot))
            result.Add(Normalize(dir));

        return result.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static List<string> ListSeasonFoldersUnder(string seriesRoot, AppSettings settings)
    {
        var result = new List<string>();
        foreach (var dir in Directory.GetDirectories(seriesRoot))
        {
            var kind = MediaItemDetector.ClassifyPath(dir, settings);
            if (kind == MediaSelectionKind.SeasonFolder)
            {
                result.Add(Normalize(dir));
            }
            else
            {
                foreach (var sub in Directory.GetDirectories(dir))
                {
                    if (MediaItemDetector.ClassifyPath(sub, settings) == MediaSelectionKind.SeasonFolder)
                        result.Add(Normalize(sub));
                }
            }
        }

        return result.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool IsUnderRoot(string path, string root) =>
        !string.IsNullOrEmpty(root) && path.StartsWith(root, StringComparison.OrdinalIgnoreCase);

    private static bool PathsEqual(string a, string b) =>
        string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string path) =>
        string.IsNullOrWhiteSpace(path)
            ? string.Empty
            : Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
}
