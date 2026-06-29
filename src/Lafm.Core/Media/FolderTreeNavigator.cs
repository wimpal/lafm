namespace Lafm.Core.Media;

public static class FolderTreeNavigator
{
    /// <summary>
    /// Returns the adjacent sibling folder in the parent directory, using the same
    /// ordering and inclusion rules as the folder tree (all direct child directories).
    /// </summary>
    public static string? GetAdjacentMediaFolder(string currentPath, int direction)
    {
        var parent = Directory.GetParent(currentPath)?.FullName;
        if (parent is null)
            return null;

        var siblingFolders = Directory.GetDirectories(parent)
            .OrderBy(d => d)
            .Select(Path.GetFullPath)
            .ToList();

        var currentFull = Path.GetFullPath(currentPath);
        var index = siblingFolders.FindIndex(p =>
            string.Equals(p, currentFull, StringComparison.OrdinalIgnoreCase));

        if (index < 0)
            return null;

        var nextIndex = index + direction;
        if (nextIndex < 0 || nextIndex >= siblingFolders.Count)
            return null;

        return siblingFolders[nextIndex];
    }
}
