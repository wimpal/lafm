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
        if (DataContext is MainViewModel vm)
        {
            vm.TreeNodeSelectRequested += OnTreeNodeSelectRequested;
            vm.RequestFocusTree += () => GetActiveFolderTree().Focus();
            vm.RequestFocusPreviewName += () =>
            {
                PreviewNameBox.Focus();
                PreviewNameBox.SelectAll();
            };
        }
    }

    private MainViewModel Vm => (MainViewModel)DataContext;

    private TreeView GetActiveFolderTree() =>
        Vm.ActiveLibrarySource == MediaLibrarySource.Pc ? PcFolderTree : NasFolderTree;

    private static bool IsEditingText() =>
        Keyboard.FocusedElement is TextBoxBase;

    private void FolderTree_OnSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (sender is TreeView tree)
            TreeViewHelper.AnchorScrollToLeft(tree);

        if (e.NewValue is FolderTreeNodeViewModel node)
            Vm.SelectedTreePath = node.FullPath;
    }

    private void TreeItem_Expanded(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is TreeViewItem { DataContext: FolderTreeNodeViewModel node })
            Vm.ExpandNodeCommand.Execute(node);
    }

    private void FolderTree_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && Vm.ShowFolderRenamePanel)
        {
            Vm.ApplyMovieCommand.Execute(null);
            e.Handled = true;
        }
    }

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

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Vm.ShowTransferProgress)
            return;

        if (e.Key == Key.F2 && (Vm.ShowFolderRenamePanel || Vm.ShowSeasonPanel))
        {
            Vm.FocusPreviewNameCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (!Vm.ShowFolderRenamePanel && !Vm.ShowSeasonPanel)
            return;

        if (IsEditingText())
            return;

        var tree = GetActiveFolderTree();

        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.Down)
            {
                Vm.SelectAdjacentMediaFolderCommand.Execute(1);
                tree.Focus();
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Up)
            {
                Vm.SelectAdjacentMediaFolderCommand.Execute(-1);
                tree.Focus();
                e.Handled = true;
                return;
            }

            if (e.Key == Key.R)
            {
                Vm.ResetPreviewFromTokensCommand.Execute(null);
                e.Handled = true;
                return;
            }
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
            TreeViewHelper.SelectNodeByPath(tree, node);
        });
    }
}
