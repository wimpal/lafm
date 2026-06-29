using Lafm.App.ViewModels;

namespace Lafm.App.Services;

public static class TreeViewVisibleOrder
{
    public static IReadOnlyList<FolderTreeNodeViewModel> GetVisibleNodes(
        IEnumerable<FolderTreeNodeViewModel> roots)
    {
        var result = new List<FolderTreeNodeViewModel>();
        foreach (var root in roots)
            CollectVisible(root, result);

        return result;
    }

    private static void CollectVisible(FolderTreeNodeViewModel node, List<FolderTreeNodeViewModel> result)
    {
        if (node.IsSyntheticRoot)
        {
            if (node.IsExpanded)
            {
                foreach (var child in node.Children)
                    CollectVisible(child, result);
            }

            return;
        }

        result.Add(node);

        if (node.IsExpanded)
        {
            foreach (var child in node.Children)
                CollectVisible(child, result);
        }
    }
}
