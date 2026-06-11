using System.IO;
using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.App.Services;

public static class FolderTreeNavigator
{
    public static string? GetAdjacentMediaFolder(string currentPath, AppSettings settings, int direction)
    {
        var parent = Directory.GetParent(currentPath)?.FullName;
        if (parent is null)
            return null;

        var mediaFolders = Directory.GetDirectories(parent)
            .Where(d =>
            {
                var kind = MediaItemDetector.ClassifyPath(d, settings);
                return kind is MediaSelectionKind.MovieFolder
                    or MediaSelectionKind.ShowFolder
                    or MediaSelectionKind.SeasonFolder;
            })
            .OrderBy(d => d, StringComparer.OrdinalIgnoreCase)
            .Select(Path.GetFullPath)
            .ToList();

        var currentFull = Path.GetFullPath(currentPath);
        var index = mediaFolders.FindIndex(p =>
            string.Equals(p, currentFull, StringComparison.OrdinalIgnoreCase));

        if (index < 0)
            return null;

        var nextIndex = index + direction;
        if (nextIndex < 0 || nextIndex >= mediaFolders.Count)
            return null;

        return mediaFolders[nextIndex];
    }
}
