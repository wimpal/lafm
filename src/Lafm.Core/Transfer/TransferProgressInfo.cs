namespace Lafm.Core.Transfer;

public enum TransferPhase
{
    Preparing,
    Copying,
    Finalizing,
    Verifying,
    CleaningUp,
    Complete,
    Failed,
    Cancelled
}

public sealed class TransferProgressInfo
{
    public TransferPhase Phase { get; init; }
    public double OverallPercent { get; init; }
    public double JobPercent { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? CurrentFileName { get; init; }
    public string? CurrentFolderName { get; init; }
    public int JobIndex { get; init; }
    public int JobCount { get; init; }
    public string JobTypeLabel { get; init; } = "Movie";
    public int FilesTotal { get; init; }
    public int FilesCompleted { get; init; }
    public long BytesTotal { get; init; }
    public long BytesCompleted { get; init; }
    public long BatchBytesTotal { get; init; }
    public long BatchBytesCompleted { get; init; }
    public double BytesPerSecond { get; init; }

    public string ItemLabel
    {
        get
        {
            if (string.IsNullOrEmpty(CurrentFolderName))
                return string.Empty;

            if (JobCount > 1 && JobIndex > 0)
                return $"{JobTypeLabel} {JobIndex} of {JobCount}: {CurrentFolderName}";

            return CurrentFolderName;
        }
    }

    public string PhaseStatusLabel => Phase switch
    {
        TransferPhase.Preparing => "Preparing",
        TransferPhase.Copying => "Copying",
        TransferPhase.Finalizing => "Finalizing on NAS",
        TransferPhase.Verifying => "Verifying",
        TransferPhase.CleaningUp => "Cleaning up",
        TransferPhase.Complete => "Complete",
        TransferPhase.Failed => "Failed",
        TransferPhase.Cancelled => "Cancelled",
        _ => string.Empty
    };

    public string OverallPercentLabel =>
        BatchBytesTotal > 0 || JobCount > 1
            ? $"Overall {OverallPercent:0}% — {PhaseStatusLabel}"
            : $"{OverallPercent:0}% — {PhaseStatusLabel}";

    public string JobPercentLabel =>
        JobCount > 1
            ? $"Folder {JobIndex} of {JobCount} ({JobTypeLabel.ToLowerInvariant()}): {JobPercent:0}% — {PhaseStatusLabel}"
            : string.Empty;

    public string FilesLabel =>
        FilesTotal > 0 ? $"{FilesCompleted} / {FilesTotal} files" : string.Empty;

    public string BytesLabel =>
        BytesTotal > 0 ? $"{FormatBytes(BytesCompleted)} / {FormatBytes(BytesTotal)}" : string.Empty;

    public string BatchBytesLabel =>
        BatchBytesTotal > 0
            ? $"All folders: {FormatBytes(BatchBytesCompleted)} / {FormatBytes(BatchBytesTotal)}"
            : string.Empty;

    public string SpeedLabel => TransferSpeedTracker.FormatMegabytesPerSecond(
        BytesPerSecond,
        Phase is TransferPhase.Copying or TransferPhase.Finalizing);

    public static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double size = bytes;
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return $"{size:0.##} {units[unit]}";
    }
}
