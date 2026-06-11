using Lafm.Core.Settings;

namespace Lafm.Core.Transfer;

public sealed record NasDestination(string FullPath, string DisplayName, bool IsDefault);

public static class NasDestinationResolver
{
    private const int DefaultScanMaxDepth = 2;

    public static IReadOnlyList<NasDestination> GetCandidates(string sourceFolder, AppSettings settings)
    {
        var nasRoot = NasPathMapper.GetNasRoot(sourceFolder, settings);
        if (string.IsNullOrEmpty(nasRoot))
            return [];

        var defaultParent = NasPathMapper.GetDefaultNasParentFolder(sourceFolder, settings);
        var containers = ScanNasContainerFolders(nasRoot);
        return BuildCandidateList(nasRoot, defaultParent, containers);
    }

    public static IReadOnlyList<NasDestination> ScanNasContainerFolders(
        string nasRoot,
        int maxDepth = DefaultScanMaxDepth)
    {
        if (string.IsNullOrWhiteSpace(nasRoot) || !Directory.Exists(nasRoot))
            return [];

        var results = new Dictionary<string, NasDestination>(StringComparer.OrdinalIgnoreCase);
        ScanContainersRecursive(nasRoot, nasRoot, depth: 0, maxDepth, results);
        return results.Values
            .OrderBy(d => d.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static IReadOnlyList<NasDestination> BuildCandidateList(
        string nasRoot,
        string defaultParent,
        IReadOnlyList<NasDestination> containerFolders)
    {
        var candidates = new Dictionary<string, NasDestination>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrEmpty(defaultParent))
        {
            candidates[NormalizePath(defaultParent)] = new NasDestination(
                NormalizePath(defaultParent),
                FormatDisplayName(NormalizePath(defaultParent), nasRoot, isDefault: true),
                true);
        }

        foreach (var container in containerFolders)
        {
            if (candidates.ContainsKey(container.FullPath))
                continue;

            candidates[container.FullPath] = container;
        }

        return candidates.Values
            .OrderByDescending(d => d.IsDefault)
            .ThenBy(d => d.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static bool IsValidNasParent(string candidatePath, string sourceFolder, AppSettings settings)
    {
        var nasRoot = NasPathMapper.GetNasRoot(sourceFolder, settings);
        if (string.IsNullOrEmpty(nasRoot))
            return false;

        var candidate = NormalizePath(candidatePath);
        if (!Directory.Exists(candidate))
            return false;

        return NasPathMapper.IsUnderNasRoot(candidate, nasRoot);
    }

    private static void ScanContainersRecursive(
        string nasRoot,
        string current,
        int depth,
        int maxDepth,
        Dictionary<string, NasDestination> results)
    {
        if (depth > maxDepth)
            return;

        IEnumerable<string> directories;
        try
        {
            directories = Directory.EnumerateDirectories(current);
        }
        catch
        {
            return;
        }

        foreach (var dir in directories)
        {
            var normalized = NormalizePath(dir);
            if (!HasSubfolders(dir))
                continue;

            results.TryAdd(
                normalized,
                new NasDestination(
                    normalized,
                    FormatDisplayName(normalized, nasRoot, isDefault: false),
                    false));

            if (depth < maxDepth)
                ScanContainersRecursive(nasRoot, dir, depth + 1, maxDepth, results);
        }
    }

    private static bool HasSubfolders(string folder)
    {
        try
        {
            return Directory.EnumerateDirectories(folder).Any();
        }
        catch
        {
            return false;
        }
    }

    private static string FormatDisplayName(string fullPath, string nasRoot, bool isDefault)
    {
        var relative = Path.GetRelativePath(nasRoot, fullPath);
        if (relative == ".")
            relative = Path.GetFileName(nasRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

        return isDefault ? $"(default) {relative}" : relative;
    }

    private static string NormalizePath(string path) =>
        Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
}
