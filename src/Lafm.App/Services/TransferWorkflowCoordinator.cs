using Lafm.Core.Settings;
using Lafm.Core.State;
using Lafm.Core.Transfer;

namespace Lafm.App.Services;

public sealed class TransferWorkflowCoordinator
{
    private readonly RobocopyTransferService _transferService;
    private readonly TransferQueueService _transferQueueService;

    public TransferWorkflowCoordinator(RobocopyTransferService transferService)
    {
        _transferService = transferService;
        _transferQueueService = new TransferQueueService(transferService);
    }

    public TransferQueueService QueueService => _transferQueueService;
    public RobocopyTransferService TransferService => _transferService;

    public string FormatScheduledCopySummary(DateTime runAt) => $"Scheduled copy: {runAt:g}";

    public void PopulateTransferQueue(AppSessionState sessionState, IReadOnlyList<string> folders)
    {
        sessionState.TransferQueue = folders
            .Select(f => new TransferQueueItem { SourcePath = f })
            .ToList();
    }

    public Task<TransferSummary> RunTransferQueueAsync(
        AppSessionState sessionState,
        AppSettings settings,
        IProgress<TransferProgressInfo> progress,
        CancellationToken token,
        IReadOnlyDictionary<string, string>? nasOverrides) =>
        _transferQueueService.RunAsync(sessionState.TransferQueue, settings, progress, token, nasOverrides);
}
