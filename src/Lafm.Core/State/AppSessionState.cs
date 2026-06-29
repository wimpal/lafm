using Lafm.Core.Rename;
using Lafm.Core.Transfer;

namespace Lafm.Core.State;

public sealed class AppSessionState
{
    public List<string> StagedCopyFolders { get; set; } = [];
    public Dictionary<string, string> NasParentOverridesBySource { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<RenameHistoryEntry> RenameHistory { get; set; } = [];
    public List<CopyHistoryEntry> CopyHistory { get; set; } = [];
    public List<TransferQueueItem> TransferQueue { get; set; } = [];
    public List<RenameQueueItem> RenameQueue { get; set; } = [];
    public DateTime? ScheduledCopyAtLocal { get; set; }
    public string? LastPcSelectedPath { get; set; }
    public string? LastNasSelectedPath { get; set; }
}

public sealed class RenameHistoryEntry
{
    public required RenameBatch Batch { get; set; }
    public DateTime AppliedAt { get; set; } = DateTime.UtcNow;
    public bool WasUndone { get; set; }
    public string SourceContext { get; set; } = string.Empty;
}

public sealed class CopyHistoryEntry
{
    public required string SourcePath { get; set; }
    public string DestinationPath { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? Error { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime FinishedAt { get; set; } = DateTime.UtcNow;
    public long BytesTotal { get; set; }
    public int FileCount { get; set; }
    public double AverageMegabytesPerSecond { get; set; }
    public string DiagnosticHint { get; set; } = string.Empty;
}

public enum QueueItemStatus
{
    Pending,
    Running,
    Paused,
    Completed,
    Failed,
    Cancelled
}

public sealed class TransferQueueItem
{
    public required string SourcePath { get; set; }
    public QueueItemStatus Status { get; set; } = QueueItemStatus.Pending;
    public string? Error { get; set; }
}

public sealed class RenameQueueItem
{
    public required string SourcePath { get; set; }
    public string ProposedName { get; set; } = string.Empty;
    public QueueItemStatus Status { get; set; } = QueueItemStatus.Pending;
    public List<RenamePlanItem> PlannedItems { get; set; } = [];
    public List<SeasonEpisodeRename> EpisodeRenames { get; set; } = [];
}
