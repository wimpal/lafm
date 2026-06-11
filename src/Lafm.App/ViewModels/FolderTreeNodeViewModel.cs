using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Lafm.Core.Media;

namespace Lafm.App.ViewModels;

public sealed partial class FolderTreeNodeViewModel : ObservableObject
{
    public string Name { get; }
    public string FullPath { get; }
    public bool IsSyntheticRoot { get; }
    public MediaSelectionKind? SelectionKind { get; }

    public ObservableCollection<FolderTreeNodeViewModel> Children { get; } = [];

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isLoaded;

    public FolderTreeNodeViewModel(string name, string fullPath, bool isSyntheticRoot = false,
        MediaSelectionKind? selectionKind = null)
    {
        Name = name;
        FullPath = fullPath;
        IsSyntheticRoot = isSyntheticRoot;
        SelectionKind = selectionKind;
    }
}
