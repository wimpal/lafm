using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Lafm.App.ViewModels;

namespace Lafm.App.Services;

public static class TreeViewHelper
{
    public static void SelectNodeByPath(TreeView tree, FolderTreeNodeViewModel node)
    {
        var container = GetTreeViewItem(tree, node);
        if (container is null)
            return;

        container.IsSelected = true;
        BringIntoViewVerticalOnly(container, tree);
        AnchorScrollToLeft(tree);
        container.Focus();
    }

    public static void AnchorScrollToLeft(TreeView tree)
    {
        if (FindScrollViewer(tree) is ScrollViewer scrollViewer)
            scrollViewer.ScrollToHorizontalOffset(0);
    }

    private static void BringIntoViewVerticalOnly(TreeViewItem item, TreeView tree)
    {
        var scrollViewer = FindScrollViewer(tree);
        if (scrollViewer is null)
        {
            item.BringIntoView();
            return;
        }

        scrollViewer.ScrollToHorizontalOffset(0);

        var transform = item.TransformToAncestor(scrollViewer);
        var top = transform.Transform(new Point(0, 0)).Y;
        var bottom = top + item.ActualHeight;
        var offset = scrollViewer.VerticalOffset;
        var viewport = scrollViewer.ViewportHeight;

        if (top < 0)
            scrollViewer.ScrollToVerticalOffset(offset + top);
        else if (bottom > viewport)
            scrollViewer.ScrollToVerticalOffset(offset + bottom - viewport);
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject element)
    {
        if (element is ScrollViewer scrollViewer)
            return scrollViewer;

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
        {
            var child = VisualTreeHelper.GetChild(element, i);
            var found = FindScrollViewer(child);
            if (found is not null)
                return found;
        }

        return null;
    }

    public static TreeViewItem? GetTreeViewItem(ItemsControl parent, FolderTreeNodeViewModel node)
    {
        if (parent.ItemContainerGenerator.ContainerFromItem(node) is TreeViewItem direct)
            return direct;

        foreach (var item in parent.Items)
        {
            if (item is not FolderTreeNodeViewModel childNode)
                continue;

            var childContainer = parent.ItemContainerGenerator.ContainerFromItem(childNode) as TreeViewItem;
            if (childContainer is null)
                continue;

            if (ReferenceEquals(childNode, node))
                return childContainer;

            childContainer.ApplyTemplate();
            childContainer.UpdateLayout();
            var found = GetTreeViewItem(childContainer, node);
            if (found is not null)
                return found;
        }

        return null;
    }

    public static void ExpandPathToNode(TreeView tree, FolderTreeNodeViewModel target)
    {
        foreach (var root in tree.Items)
        {
            if (root is FolderTreeNodeViewModel rootNode)
                ExpandRecursive(tree, rootNode, target);
        }
    }

    private static bool ExpandRecursive(ItemsControl parent, FolderTreeNodeViewModel current, FolderTreeNodeViewModel target)
    {
        if (ReferenceEquals(current, target))
            return true;

        foreach (var child in current.Children)
        {
            if (!ExpandRecursive(parent, child, target))
                continue;

            if (parent.ItemContainerGenerator.ContainerFromItem(current) is TreeViewItem container)
                container.IsExpanded = true;

            return true;
        }

        return false;
    }
}
