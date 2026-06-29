using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Lafm.App.ViewModels;

namespace Lafm.App.Services;

public static class FolderTreeMultiSelectBehavior
{
    private static readonly Dictionary<TreeView, SelectState> States = new();

    private sealed class SelectState
    {
        public required MainViewModel ViewModel { get; init; }
        public string? AnchorPath;
    }

    public static void Attach(TreeView tree, MainViewModel viewModel)
    {
        var state = new SelectState { ViewModel = viewModel };
        States[tree] = state;

        tree.PreviewMouseLeftButtonDown += (_, e) => OnPreviewMouseLeftButtonDown(tree, e);
    }

    public static void SelectSingleNode(TreeView tree, FolderTreeNodeViewModel node)
    {
        if (!States.TryGetValue(tree, out var state))
            return;

        state.AnchorPath = node.FullPath;
        state.ViewModel.SetTreeSelection(node.FullPath, [node.FullPath]);
        TreeViewHelper.SelectNodeByPath(tree, node);
    }

    private static void OnPreviewMouseLeftButtonDown(TreeView tree, MouseButtonEventArgs e)
    {
        if (!States.TryGetValue(tree, out var state))
            return;

        if (IsExpanderClick(e.OriginalSource as DependencyObject))
            return;

        var node = GetNodeFromEvent(e.OriginalSource as DependencyObject);
        if (node is null)
            return;

        e.Handled = true;

        if (e.ClickCount == 2)
        {
            if (!state.ViewModel.SelectedTreePaths.Contains(node.FullPath))
                HandlePlainClick(tree, state, node);

            ToggleNodeExpansion(state.ViewModel, node);
        }
        else if (node.IsSyntheticRoot)
        {
            HandlePlainClick(tree, state, node);
        }
        else
        {
            var modifiers = Keyboard.Modifiers;
            if ((modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
                HandleShiftClick(tree, state, node);
            else if ((modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                HandleCtrlClick(tree, state, node);
            else
                HandlePlainClick(tree, state, node);
        }

        var container = TreeViewHelper.GetTreeViewItem(tree, node);
        container?.Focus();
        TreeViewHelper.AnchorScrollToLeft(tree);
    }

    private static void HandlePlainClick(TreeView tree, SelectState state, FolderTreeNodeViewModel node)
    {
        var isOnlySelected = state.ViewModel.SelectedTreePaths.Contains(node.FullPath)
            && state.ViewModel.SelectedTreeCount == 1;

        if (isOnlySelected)
        {
            state.ViewModel.ClearTreeSelection();
            state.AnchorPath = null;
        }
        else
        {
            state.AnchorPath = node.FullPath;
            state.ViewModel.SetTreeSelection(node.FullPath, [node.FullPath]);
        }

        SyncPrimarySelection(tree, state.ViewModel);
    }

    private static void ToggleNodeExpansion(MainViewModel vm, FolderTreeNodeViewModel node)
    {
        if (node.IsExpanded)
        {
            node.IsExpanded = false;
            return;
        }

        if (!node.IsLoaded)
            vm.ExpandNodeCommand.Execute(node);
        else
            node.IsExpanded = true;
    }

    private static void HandleCtrlClick(TreeView tree, SelectState state, FolderTreeNodeViewModel node)
    {
        state.AnchorPath = node.FullPath;
        state.ViewModel.ToggleTreeSelection(node.FullPath, node.FullPath);
        SyncPrimarySelection(tree, state.ViewModel);
    }

    private static void HandleShiftClick(TreeView tree, SelectState state, FolderTreeNodeViewModel node)
    {
        var visible = TreeViewVisibleOrder.GetVisibleNodes(
            state.ViewModel.IsPcLibraryActive
                ? state.ViewModel.PcTreeRoots
                : state.ViewModel.NasTreeRoots);

        var anchorPath = state.AnchorPath ?? state.ViewModel.SelectedTreePath;
        if (string.IsNullOrEmpty(anchorPath))
        {
            state.AnchorPath = node.FullPath;
            state.ViewModel.SetTreeSelection(node.FullPath, [node.FullPath]);
            SyncPrimarySelection(tree, state.ViewModel);
            return;
        }

        var anchorIndex = IndexOfPath(visible, anchorPath);
        var clickedIndex = IndexOfPath(visible, node.FullPath);
        if (anchorIndex < 0 || clickedIndex < 0)
        {
            state.ViewModel.SetTreeSelection(node.FullPath, [node.FullPath]);
            SyncPrimarySelection(tree, state.ViewModel);
            return;
        }

        var start = Math.Min(anchorIndex, clickedIndex);
        var end = Math.Max(anchorIndex, clickedIndex);
        var rangePaths = visible
            .Skip(start)
            .Take(end - start + 1)
            .Select(n => n.FullPath)
            .ToList();

        state.ViewModel.SetTreeSelection(node.FullPath, rangePaths);
        SyncPrimarySelection(tree, state.ViewModel);
    }

    private static int IndexOfPath(IReadOnlyList<FolderTreeNodeViewModel> visible, string path)
    {
        for (var i = 0; i < visible.Count; i++)
        {
            if (string.Equals(visible[i].FullPath, path, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    private static void SyncPrimarySelection(TreeView tree, MainViewModel vm)
    {
        var primary = vm.SelectedTreePath;
        if (string.IsNullOrEmpty(primary))
            return;

        var node = vm.FindTreeNodeByPath(primary);
        if (node is not null)
            TreeViewHelper.SelectNodeByPath(tree, node);
    }

    private static bool IsExpanderClick(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ToggleButton)
                return true;

            if (source is TreeViewItem)
                return false;

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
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
}
