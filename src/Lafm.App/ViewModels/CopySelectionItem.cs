using CommunityToolkit.Mvvm.ComponentModel;

namespace Lafm.App.ViewModels;

public sealed partial class CopySelectionItem : ObservableObject
{
    public required string FullPath { get; init; }

    public required string DisplayName { get; init; }

    [ObservableProperty]
    private bool _isSelected;
}
