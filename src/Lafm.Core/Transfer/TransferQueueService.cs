using Lafm.Core.Settings;
using Lafm.Core.State;

namespace Lafm.Core.Transfer;

public sealed class TransferQueueService
{
    private readonly RobocopyTransferService _transferService;

    public bool IsPaused { get; private set; }

    public TransferQueueService(RobocopyTransferService transferService)
    {
        _transferService = transferService;
    }

    public void Pause() => IsPaused = true;

    public void Resume() => IsPaused = false;

    public async Task<TransferSummary> RunAsync(
        IList<TransferQueueItem> queue,
        AppSettings settings,
        IProgress<TransferProgressInfo>? progress = null,
        CancellationToken cancellationToken = default,
        IReadOnlyDictionary<string, string>? nasParentOverridesBySource = null)
    {
        var pending = queue
            .Where(q => q.Status is QueueItemStatus.Pending or QueueItemStatus.Paused)
            .ToList();

        if (pending.Count == 0)
            return new TransferSummary { Items = [] };

        var folderBytes = await Task.Run(() => pending.ToDictionary(
            item => item.SourcePath,
            item => RobocopyTransferService.MeasureFolderTransferBytes(item.SourcePath, settings),
            StringComparer.OrdinalIgnoreCase)).ConfigureAwait(false);
        var queueBytesTotal = folderBytes.Values.Sum();
        var queueFolderCount = pending.Count;
        long queueBytesCompleted = 0;

        var results = new List<TransferItemResult>();
        for (var index = 0; index < pending.Count; index++)
        {
            var item = pending[index];
            cancellationToken.ThrowIfCancellationRequested();
            if (IsPaused)
            {
                item.Status = QueueItemStatus.Paused;
                break;
            }

            item.Status = QueueItemStatus.Running;
            var folderIndex = index + 1;
            var bytesBeforeFolder = queueBytesCompleted;

            try
            {
                var folderProgress = CreateQueueProgress(
                    progress,
                    bytesBeforeFolder,
                    queueBytesTotal,
                    folderIndex,
                    queueFolderCount);

                var summary = await _transferService.CopyFoldersToNasAsync(
                    [item.SourcePath],
                    settings,
                    folderProgress,
                    cancellationToken,
                    nasParentOverridesBySource).ConfigureAwait(false);

                results.AddRange(summary.Items);
                item.Status = summary.FailureCount == 0 ? QueueItemStatus.Completed : QueueItemStatus.Failed;
                item.Error = summary.Items.FirstOrDefault(i => !i.Success)?.Error;
            }
            catch (OperationCanceledException)
            {
                item.Status = QueueItemStatus.Cancelled;
                throw;
            }
            catch (Exception ex)
            {
                item.Status = QueueItemStatus.Failed;
                item.Error = ex.Message;
                results.Add(new TransferItemResult(item.SourcePath, string.Empty, false, ex.Message));
            }

            queueBytesCompleted += folderBytes[item.SourcePath];
        }

        return new TransferSummary { Items = results };
    }

    private static IProgress<TransferProgressInfo>? CreateQueueProgress(
        IProgress<TransferProgressInfo>? progress,
        long bytesBeforeFolder,
        long queueBytesTotal,
        int folderIndex,
        int folderCount)
    {
        if (progress is null)
            return null;

        return new Progress<TransferProgressInfo>(inner =>
        {
            var folderBytesDone = inner.BytesCompleted;
            var batchBytesCompleted = bytesBeforeFolder + folderBytesDone;
            var overallPercent = queueBytesTotal > 0
                ? Math.Min(100, batchBytesCompleted / (double)queueBytesTotal * 100)
                : inner.OverallPercent;

            progress.Report(new TransferProgressInfo
            {
                Phase = inner.Phase,
                OverallPercent = overallPercent,
                JobPercent = inner.JobPercent,
                Message = inner.Message,
                CurrentFileName = inner.CurrentFileName,
                CurrentFolderName = inner.CurrentFolderName,
                JobIndex = folderIndex,
                JobCount = folderCount,
                JobTypeLabel = inner.JobTypeLabel,
                FilesTotal = inner.FilesTotal,
                FilesCompleted = inner.FilesCompleted,
                BytesTotal = inner.BytesTotal,
                BytesCompleted = inner.BytesCompleted,
                BatchBytesTotal = queueBytesTotal,
                BatchBytesCompleted = batchBytesCompleted,
                BytesPerSecond = inner.BytesPerSecond
            });
        });
    }
}
