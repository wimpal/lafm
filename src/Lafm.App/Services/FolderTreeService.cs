using System.IO;
using Lafm.App.ViewModels;

namespace Lafm.App.Services;

public sealed class FolderTreeService
{
    public FolderTreeNodeViewModel? FindNodeByPath(IEnumerable<FolderTreeNodeViewModel> roots, string fullPath)
    {
        var normalized = NormalizePath(fullPath);
        foreach (var root in roots)
        {
            var found = FindNodeRecursive(root, normalized);
            if (found is not null)
                return found;
        }

        return null;
    }

    public bool EnsurePathExpanded(
        IEnumerable<FolderTreeNodeViewModel> roots,
        string targetPath,
        Action<FolderTreeNodeViewModel> ensureLoaded)
    {
        var normalized = NormalizePath(targetPath);
        foreach (var root in roots)
        {
            var rootPath = NormalizePath(root.FullPath);
            if (!normalized.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase))
                continue;

            root.IsExpanded = true;
            ensureLoaded(root);

            if (string.Equals(rootPath, normalized, StringComparison.OrdinalIgnoreCase))
                return true;

            if (ExpandToPath(root, normalized, ensureLoaded))
                return true;
        }

        return false;
    }

    public async Task<bool> EnsurePathExpandedAsync(
        IEnumerable<FolderTreeNodeViewModel> roots,
        string targetPath,
        Func<FolderTreeNodeViewModel, Task> ensureLoadedAsync)
    {
        var normalized = NormalizePath(targetPath);
        foreach (var root in roots)
        {
            var rootPath = NormalizePath(root.FullPath);
            if (!normalized.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase))
                continue;

            root.IsExpanded = true;
            await ensureLoadedAsync(root).ConfigureAwait(false);

            if (string.Equals(rootPath, normalized, StringComparison.OrdinalIgnoreCase))
                return true;

            if (await ExpandToPathAsync(root, normalized, ensureLoadedAsync).ConfigureAwait(false))
                return true;
        }

        return false;
    }

    private static bool ExpandToPath(
        FolderTreeNodeViewModel node,
        string targetPath,
        Action<FolderTreeNodeViewModel> ensureLoaded)
    {
        foreach (var child in node.Children)
        {
            var childPath = NormalizePath(child.FullPath);
            if (targetPath.Equals(childPath, StringComparison.OrdinalIgnoreCase)
                || targetPath.StartsWith(childPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                child.IsExpanded = true;
                ensureLoaded(child);

                if (targetPath.Equals(childPath, StringComparison.OrdinalIgnoreCase))
                    return true;

                if (ExpandToPath(child, targetPath, ensureLoaded))
                    return true;
            }
        }

        return false;
    }

    private static async Task<bool> ExpandToPathAsync(
        FolderTreeNodeViewModel node,
        string targetPath,
        Func<FolderTreeNodeViewModel, Task> ensureLoadedAsync)
    {
        foreach (var child in node.Children)
        {
            var childPath = NormalizePath(child.FullPath);
            if (targetPath.Equals(childPath, StringComparison.OrdinalIgnoreCase)
                || targetPath.StartsWith(childPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                child.IsExpanded = true;
                await ensureLoadedAsync(child).ConfigureAwait(false);

                if (targetPath.Equals(childPath, StringComparison.OrdinalIgnoreCase))
                    return true;

                if (await ExpandToPathAsync(child, targetPath, ensureLoadedAsync).ConfigureAwait(false))
                    return true;
            }
        }

        return false;
    }

    private static FolderTreeNodeViewModel? FindNodeRecursive(FolderTreeNodeViewModel node, string normalizedPath)
    {
        if (string.Equals(NormalizePath(node.FullPath), normalizedPath, StringComparison.OrdinalIgnoreCase))
            return node;

        foreach (var child in node.Children)
        {
            var found = FindNodeRecursive(child, normalizedPath);
            if (found is not null)
                return found;
        }

        return null;
    }

    private static string NormalizePath(string path) =>
        Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
}
