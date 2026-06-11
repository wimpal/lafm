namespace Lafm.Core.Transfer;

public sealed record TransferItemResult(
    string SourcePath,
    string DestinationPath,
    bool Success,
    string? Error = null);

public sealed class TransferSummary
{
    public required IReadOnlyList<TransferItemResult> Items { get; init; }

    public int SuccessCount => Items.Count(i => i.Success);

    public int FailureCount => Items.Count(i => !i.Success);

    public int VerifyFailedCount => Items.Count(i =>
        !i.Success && i.Error is not null
        && (i.Error.Contains("not found on NAS", StringComparison.OrdinalIgnoreCase)
            || i.Error.Contains("Size mismatch", StringComparison.OrdinalIgnoreCase)));

    public string FormatSummaryMessage()
    {
        if (Items.Count == 0)
            return "No files transferred.";

        return $"Copied and verified: {SuccessCount}, " +
               $"verify failed: {VerifyFailedCount}, " +
               $"other failed: {FailureCount - VerifyFailedCount}";
    }
}
