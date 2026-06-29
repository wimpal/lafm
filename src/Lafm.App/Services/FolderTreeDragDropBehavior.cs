using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Lafm.App.ViewModels;
using Lafm.Core.Media;

namespace Lafm.App.Services;

public static class FolderTreeDragDropBehavior
{
    public const string DragFormat = "LafmFolderPath";
    public const string DragFormats = "LafmFolderPaths";

    private static readonly Dictionary<TreeView, DragState> States = new();

    private sealed class DragState
    {
        public required MainViewModel ViewModel { get; init; }
        public Point DragStartPoint;
        public FolderTreeNodeViewModel? DragSourceNode;
        public TreeViewItem? HighlightedItem;
    }

    public static void Attach(TreeView tree, MainViewModel viewModel)
    {
        var state = new DragState { ViewModel = viewModel };
        States[tree] = state;

        tree.AllowDrop = true;
        tree.PreviewMouseLeftButtonDown += (_, e) => OnPreviewMouseLeftButtonDown(tree, e);
        tree.PreviewMouseMove += (_, e) => OnPreviewMouseMove(tree, e);
        tree.DragOver += (_, e) => OnDragOver(tree, e);
        tree.DragLeave += (_, _) => ClearHighlight(tree);
        tree.Drop += (_, e) => OnDrop(tree, e);
    }

    private static void OnPreviewMouseLeftButtonDown(TreeView tree, MouseButtonEventArgs e)
    {
        var state = States[tree];
        state.DragStartPoint = e.GetPosition(null);
        state.DragSourceNode = GetNodeFromEvent(e.OriginalSource as DependencyObject);
    }

    private static void OnPreviewMouseMove(TreeView tree, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
            return;

        var state = States[tree];
        var node = state.DragSourceNode;
        if (node is null || node.IsSyntheticRoot || node.IsLooseMovieFile)
            return;

        var position = e.GetPosition(null);
        if (Math.Abs(position.X - state.DragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(position.Y - state.DragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        if (!state.ViewModel.SelectedTreePaths.Contains(node.FullPath))
            FolderTreeMultiSelectBehavior.SelectSingleNode(tree, node);

        var paths = FolderSelectionNormalizer.NormalizeTopLevelSelections(state.ViewModel.SelectedTreePaths);
        if (paths.Count == 0)
            return;

        var data = new DataObject();
        if (paths.Count > 1)
            data.SetData(DragFormats, paths.ToArray());
        else
            data.SetData(DragFormat, paths[0]);

        DragDrop.DoDragDrop(tree, data, DragDropEffects.Move);
        state.DragSourceNode = null;
        ClearHighlight(tree);
    }

    private static IReadOnlyList<string> GetDraggedPaths(IDataObject data)
    {
        if (data.GetDataPresent(DragFormats) && data.GetData(DragFormats) is string[] paths && paths.Length > 0)
            return paths;

        if (data.GetDataPresent(DragFormat) && data.GetData(DragFormat) is string path && !string.IsNullOrEmpty(path))
            return [path];

        return [];
    }

    private static void OnDragOver(TreeView tree, DragEventArgs e)
    {
        var sourcePaths = GetDraggedPaths(e.Data);
        if (sourcePaths.Count == 0)
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        var targetNode = GetNodeFromEvent(e.OriginalSource as DependencyObject);
        if (targetNode is null)
        {
            e.Effects = DragDropEffects.None;
            ClearHighlight(tree);
            e.Handled = true;
            return;
        }

        var state = States[tree];
        if (state.ViewModel.CanDropFoldersOn(sourcePaths, targetNode.FullPath))
        {
            e.Effects = DragDropEffects.Move;
            SetHighlight(tree, GetTreeViewItemFromEvent(e.OriginalSource as DependencyObject));
        }
        else
        {
            e.Effects = DragDropEffects.None;
            ClearHighlight(tree);
        }

        e.Handled = true;
    }

    private static void OnDrop(TreeView tree, DragEventArgs e)
    {
        ClearHighlight(tree);

        var sourcePaths = GetDraggedPaths(e.Data);
        if (sourcePaths.Count == 0)
            return;

        var targetNode = GetNodeFromEvent(e.OriginalSource as DependencyObject);
        if (targetNode is null)
            return;

        var state = States[tree];
        state.ViewModel.TryMoveTreeFolders(sourcePaths, targetNode.FullPath);
        e.Handled = true;
    }

    private static FolderTreeNodeViewModel? GetNodeFromEvent(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is TreeViewItem { DataContext: FolderTreeNodeViewModel node })
                return node;

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    private static TreeViewItem? GetTreeViewItemFromEvent(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is TreeViewItem item)
                return item;

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    private static void SetHighlight(TreeView tree, TreeViewItem? item)
    {
        var state = States[tree];
        if (ReferenceEquals(state.HighlightedItem, item))
            return;

        ClearHighlight(tree);
        if (item is null)
            return;

        state.HighlightedItem = item;
        item.Background = new SolidColorBrush(Color.FromRgb(0xD0, 0xE8, 0xFF));
    }

    private static void ClearHighlight(TreeView tree)
    {
        if (!States.TryGetValue(tree, out var state) || state.HighlightedItem is null)
            return;

        state.HighlightedItem.ClearValue(TreeViewItem.BackgroundProperty);
        state.HighlightedItem = null;
    }
}
