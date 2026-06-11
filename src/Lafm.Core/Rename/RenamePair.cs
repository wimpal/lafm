namespace Lafm.Core.Rename;

public sealed record RenamePair(string OldFullPath, string NewFullPath);

public sealed class RenameBatch
{
    public required List<RenamePair> Pairs { get; init; }
    public DateTime AppliedAt { get; init; } = DateTime.UtcNow;
}

public sealed class RenameResult
{
    public bool Success { get; init; }
    public string? ErrorMessage { get; init; }
    public RenameBatch? Batch { get; init; }
}
