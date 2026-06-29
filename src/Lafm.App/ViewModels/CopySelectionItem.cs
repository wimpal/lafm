using CommunityToolkit.Mvvm.ComponentModel;
using Lafm.Core.Transfer;

namespace Lafm.App.ViewModels;

public sealed partial class CopySelectionItem : ObservableObject
{
    public required string FullPath { get; init; }

    public required string DisplayName { get; init; }

    public string DestinationPath { get; init; } = string.Empty;

    public NasComparisonStatus NasStatus { get; init; } = NasComparisonStatus.Unknown;

    public string StatusText { get; init; } = string.Empty;

    public long BytesTotal { get; init; }

    public int FileCount { get; init; }

    [ObservableProperty]
    private bool _isSelected;
}
