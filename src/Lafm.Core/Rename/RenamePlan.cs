namespace Lafm.Core.Rename;

public enum RenamePlanSeverity
{
    Info,
    Warning,
    Conflict
}

public sealed class RenamePlanItem
{
    public required string OldFullPath { get; init; }
    public required string NewFullPath { get; init; }
    public RenamePlanSeverity Severity { get; init; } = RenamePlanSeverity.Info;
    public string Message { get; init; } = string.Empty;
}

public sealed class RenamePlan
{
    public required string Title { get; init; }
    public List<RenamePlanItem> Items { get; init; } = [];
    public List<string> Warnings { get; init; } = [];
    public List<string> Conflicts { get; init; } = [];

    public bool HasConflicts => Conflicts.Count > 0 || Items.Any(i => i.Severity == RenamePlanSeverity.Conflict);

    public bool HasApplicableRenames => Items.Any(i => i.Severity != RenamePlanSeverity.Conflict);

    public RenameBatch ToBatch() =>
        new()
        {
            Pairs = Items
                .Where(i => i.Severity != RenamePlanSeverity.Conflict)
                .Select(i => new RenamePair(i.OldFullPath, i.NewFullPath))
                .ToList()
        };
}
