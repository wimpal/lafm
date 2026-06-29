namespace Lafm.Core.Media;

public static class FolderSelectionNormalizer
{
    /// <summary>
    /// When both a parent and child folder are selected, keep only the parent
    /// (the child would be affected by operating on the parent anyway).
    /// </summary>
    public static IReadOnlyList<string> NormalizeTopLevelSelections(IEnumerable<string> paths)
    {
        var list = paths
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var result = new List<string>();
        foreach (var path in list)
        {
            var isDescendantOfAnother = list.Any(other =>
                !string.Equals(other, path, StringComparison.OrdinalIgnoreCase)
                && MediaPathGuard.IsDescendantOf(path, other));

            if (!isDescendantOfAnother)
                result.Add(path);
        }

        return result;
    }
}
