using Lafm.Core.Rename;

namespace Lafm.Core.Media;

public sealed class FolderOperationPlan
{
    public bool IsValid { get; init; }
    public string? ErrorMessage { get; init; }
    public string? WarningMessage { get; init; }
    public int ItemCount { get; init; }
    public string? ParentPath { get; init; }
    public string? SourcePath { get; init; }
    public string? TargetPath { get; init; }
    public string? FolderName { get; init; }
}

public sealed class FolderOperationResult
{
    public bool Success { get; init; }
    public string? ErrorMessage { get; init; }
    public string? OldPath { get; init; }
    public string? NewPath { get; init; }
    public RenameBatch? Batch { get; init; }
}
