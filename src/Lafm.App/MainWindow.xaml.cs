using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Lafm.App.Services;
using Lafm.App.ViewModels;
using Lafm.Core.Media;

namespace Lafm.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        WindowThemeHelper.ApplyTo(this);
        if (DataContext is MainViewModel vm)
        {
            vm.TreeNodeSelectRequested += OnTreeNodeSelectRequested;
            vm.RequestFocusTree += () => GetActiveFolderTree().Focus();
            vm.RequestFocusPreviewName += () =>
            {
                if (vm.ShowCollectionPanel)
                {
                    CollectionMoviePreviewBox.Focus();
                    CollectionMoviePreviewBox.SelectAll();
                }
                else if (vm.ShowBookRenamePanel)
                {
                    BookFolderNameBox.Focus();
                    BookFolderNameBox.SelectAll();
                }
                else
                {
                    PreviewNameBox.Focus();
                    PreviewNameBox.SelectAll();
                }
            };

            FolderTreeDragDropBehavior.Attach(PcFolderTree, vm);
            FolderTreeDragDropBehavior.Attach(NasFolderTree, vm);
            FolderTreeMultiSelectBehavior.Attach(PcFolderTree, vm);
            FolderTreeMultiSelectBehavior.Attach(NasFolderTree, vm);
            vm.CommitPendingEdits += CommitPendingGridEdits;
        }
    }

    private void CommitPendingGridEdits()
    {
        if (!Vm.ShowSeasonPanel)
            return;

        EpisodeDataGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        EpisodeDataGrid.CommitEdit(DataGridEditingUnit.Row, true);
    }
    private MainViewModel Vm => (MainViewModel)DataContext;

    private void MainWindow_OnClosing(object sender, System.ComponentModel.CancelEventArgs e) =>
        ShutdownTransfers();

    public void ShutdownTransfers()
    {
        if (DataContext is MainViewModel vm)
            vm.ShutdownTransfers();
    }

    private TreeView GetActiveFolderTree() =>
        Vm.ActiveLibrarySource == MediaLibrarySource.Pc ? PcFolderTree : NasFolderTree;

    private static bool IsEditingText() =>
        Keyboard.FocusedElement is TextBoxBase;

    private void FolderTree_OnSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (sender is TreeView tree)
            TreeViewHelper.AnchorScrollToLeft(tree);
    }

    private void TreeItem_Expanded(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is TreeViewItem { DataContext: FolderTreeNodeViewModel node })
            Vm.ExpandNodeCommand.Execute(node);
    }

    private void FolderTree_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (IsEditingText())
            return;

        if (e.Key == Key.F2)
        {
            if (GetSelectedTreeNode(sender as TreeView) is FolderTreeNodeViewModel node && !node.IsSyntheticRoot)
            {
                Vm.RenameTreeFolderCommand.Execute(node);
                e.Handled = true;
                return;
            }
        }

        if (e.Key == Key.Delete)
        {
            Vm.DeleteTreeFolderCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.N && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            Vm.CreateChildFolderCommand.Execute(GetSelectedTreeNode(sender as TreeView));
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None
            && (Vm.ShowFolderRenamePanel || Vm.ShowCollectionPanel || Vm.ShowBookRenamePanel))
        {
            Vm.ApplyMovieCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if ((e.Key == Key.Up || e.Key == Key.Down)
            && Keyboard.Modifiers == ModifierKeys.None
            && (Vm.ShowFolderRenamePanel || Vm.ShowSeasonPanel || Vm.ShowCollectionPanel || Vm.ShowBookRenamePanel))
        {
            var direction = e.Key == Key.Down ? 1 : -1;
            if (Vm.ShowCollectionPanel)
                Vm.SelectAdjacentCollectionMovieCommand.Execute(direction);
            else
                Vm.SelectAdjacentMediaFolderCommand.Execute(direction);
            e.Handled = true;
        }
    }

    private void FolderTreeContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu)
            return;

        var clickedNode = menu.PlacementTarget is TreeViewItem { DataContext: FolderTreeNodeViewModel treeNode }
            ? treeNode
            : null;

        if (clickedNode is not null
            && !clickedNode.IsSyntheticRoot
            && !Vm.SelectedTreePaths.Contains(clickedNode.FullPath))
        {
            FolderTreeMultiSelectBehavior.SelectSingleNode(GetActiveFolderTree(), clickedNode);
        }

        var selectedCount = Vm.SelectedTreeCount;
        var isSynthetic = clickedNode?.IsSyntheticRoot == true;
        var singleSelection = selectedCount <= 1;

        if (menu.Items.Count >= 10
            && menu.Items[0] is MenuItem newFolder
            && menu.Items[1] is MenuItem renameFolder
            && menu.Items[2] is MenuItem deleteFolder
            && menu.Items[4] is MenuItem deleteAllCopiedMovies
            && menu.Items[5] is MenuItem deleteAllCopiedSeries
            && menu.Items[6] is MenuItem deleteAllCopiedDocumentaries
            && menu.Items[7] is MenuItem deleteAllCopiedBooks
            && menu.Items[9] is MenuItem moveToOwnFolder)
        {
            var isLooseMovie = clickedNode?.IsLooseMovieFile == true;
            var selectedLooseMovieCount = Vm.SelectedTreePaths.Count(p =>
                Vm.FindTreeNodeByPath(p)?.IsLooseMovieFile == true);
            var allSelectedAreLooseMovies = selectedCount > 0 && selectedLooseMovieCount == selectedCount;
            newFolder.IsEnabled = clickedNode is not null && singleSelection && !isLooseMovie;
            renameFolder.IsEnabled = clickedNode is not null && !isSynthetic && singleSelection && !isLooseMovie;
            deleteFolder.IsEnabled = selectedCount > 0
                && !isLooseMovie
                && Vm.SelectedTreePaths.Any(p =>
                {
                    var n = Vm.FindTreeNodeByPath(p);
                    return n is not null && !n.IsSyntheticRoot && !n.IsLooseMovieFile;
                });
            deleteFolder.Header = selectedCount > 1 ? $"Delete ({selectedCount})" : "Delete";

            var isMoviesRoot = clickedNode is not null
                && clickedNode.IsSyntheticRoot
                && Vm.IsPcMoviesSyntheticRoot(clickedNode);
            var isSeriesRoot = clickedNode is not null
                && clickedNode.IsSyntheticRoot
                && Vm.IsPcSeriesSyntheticRoot(clickedNode);
            var isDocumentariesRoot = clickedNode is not null
                && clickedNode.IsSyntheticRoot
                && Vm.IsPcDocumentariesSyntheticRoot(clickedNode);
            var isBooksRoot = clickedNode is not null
                && clickedNode.IsSyntheticRoot
                && Vm.IsPcBooksSyntheticRoot(clickedNode);
            var showCopiedDelete = Vm.IsPcLibraryActive
                && (isMoviesRoot || isSeriesRoot || isDocumentariesRoot || isBooksRoot);

            deleteAllCopiedMovies.Visibility = isMoviesRoot ? Visibility.Visible : Visibility.Collapsed;
            deleteAllCopiedSeries.Visibility = isSeriesRoot ? Visibility.Visible : Visibility.Collapsed;
            deleteAllCopiedDocumentaries.Visibility = isDocumentariesRoot ? Visibility.Visible : Visibility.Collapsed;
            deleteAllCopiedBooks.Visibility = isBooksRoot ? Visibility.Visible : Visibility.Collapsed;
            if (menu.Items[3] is UIElement copiedDeleteSeparator)
                copiedDeleteSeparator.Visibility = showCopiedDelete ? Visibility.Visible : Visibility.Collapsed;
            if (menu.Items[8] is UIElement moveSeparator)
                moveSeparator.Visibility = showCopiedDelete ? Visibility.Visible : Visibility.Collapsed;

            if (isMoviesRoot)
            {
                var copiedCount = Vm.CountCopiedCandidatesUnderRoot(clickedNode!.FullPath);
                deleteAllCopiedMovies.IsEnabled = copiedCount > 0;
                deleteAllCopiedMovies.Header = copiedCount > 0
                    ? $"Delete all copied movies ({copiedCount})"
                    : "Delete all copied movies";
            }

            if (isSeriesRoot)
            {
                var copiedCount = Vm.CountCopiedCandidatesUnderRoot(clickedNode!.FullPath);
                deleteAllCopiedSeries.IsEnabled = copiedCount > 0;
                deleteAllCopiedSeries.Header = copiedCount > 0
                    ? $"Delete all copied series ({copiedCount})"
                    : "Delete all copied series";
            }

            if (isDocumentariesRoot)
            {
                var copiedCount = Vm.CountCopiedCandidatesUnderRoot(clickedNode!.FullPath);
                deleteAllCopiedDocumentaries.IsEnabled = copiedCount > 0;
                deleteAllCopiedDocumentaries.Header = copiedCount > 0
                    ? $"Delete all copied documentaries ({copiedCount})"
                    : "Delete all copied documentaries";
            }

            if (isBooksRoot)
            {
                var copiedCount = Vm.CountCopiedCandidatesUnderRoot(clickedNode!.FullPath);
                deleteAllCopiedBooks.IsEnabled = copiedCount > 0;
                deleteAllCopiedBooks.Header = copiedCount > 0
                    ? $"Delete all copied books ({copiedCount})"
                    : "Delete all copied books";
            }

            moveToOwnFolder.IsEnabled = allSelectedAreLooseMovies;
            moveToOwnFolder.Header = selectedLooseMovieCount > 1
                ? $"Move to own folder ({selectedLooseMovieCount})"
                : "Move to own folder";
        }
    }

    private static FolderTreeNodeViewModel? GetSelectedTreeNode(TreeView? tree) =>
        tree?.SelectedItem as FolderTreeNodeViewModel;
    private void PreviewNameBox_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control && Vm.ShowFolderRenamePanel)
        {
            Vm.ApplyMovieCommand.Execute(null);
            e.Handled = true;
            GetActiveFolderTree().Focus();
        }
        else if (e.Key == Key.Escape)
        {
            GetActiveFolderTree().Focus();
            e.Handled = true;
        }
    }

    private void BookFolderNameBox_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control && Vm.ShowBookRenamePanel)
        {
            Vm.ApplyMovieCommand.Execute(null);
            e.Handled = true;
            GetActiveFolderTree().Focus();
        }
        else if (e.Key == Key.Escape)
        {
            GetActiveFolderTree().Focus();
            e.Handled = true;
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F1)
        {
            Vm.ShowKeyboardShortcutsCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F2 && (Vm.ShowFolderRenamePanel || Vm.ShowSeasonPanel || Vm.ShowCollectionPanel || Vm.ShowBookRenamePanel))
        {
            Vm.FocusPreviewNameCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F2 && Keyboard.FocusedElement is TreeView)
            return;
        if (!Vm.ShowFolderRenamePanel && !Vm.ShowSeasonPanel && !Vm.ShowCollectionPanel && !Vm.ShowBookRenamePanel)
            return;

        if (IsEditingText())
            return;

        var tree = GetActiveFolderTree();

        if (Keyboard.Modifiers is ModifierKeys.Control or ModifierKeys.None
            && e.Key is Key.Up or Key.Down)
        {
            var direction = e.Key == Key.Down ? 1 : -1;
            if (Vm.ShowCollectionPanel)
                Vm.SelectAdjacentCollectionMovieCommand.Execute(direction);
            else if (Vm.ShowFolderRenamePanel || Vm.ShowSeasonPanel || Vm.ShowBookRenamePanel)
                Vm.SelectAdjacentMediaFolderCommand.Execute(direction);
            else
                return;

            tree.Focus();
            e.Handled = true;
            return;
        }

        if (Vm.ShowBookRenamePanel)
            return;

        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.R)
        {
            Vm.ResetPreviewFromTokensCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key is >= Key.D1 and <= Key.D9)
        {
            Vm.ToggleTokenByIndexCommand.Execute((int)e.Key - (int)Key.D1);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Space)
        {
            Vm.ToggleFocusedTokenCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.B)
        {
            Vm.BlacklistFocusedTokenCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Right)
        {
            Vm.MoveTokenFocusCommand.Execute(1);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Left)
        {
            Vm.MoveTokenFocusCommand.Execute(-1);
            e.Handled = true;
        }
    }

    private void OnTreeNodeSelectRequested(FolderTreeNodeViewModel node)
    {
        Dispatcher.BeginInvoke(() =>
        {
            var tree = GetActiveFolderTree();
            TreeViewHelper.ExpandPathToNode(tree, node);
            tree.UpdateLayout();
            FolderTreeMultiSelectBehavior.SelectSingleNode(tree, node);
        });
    }
}
