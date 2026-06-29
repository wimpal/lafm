using System.IO;
using Lafm.Core.Rename;
using Lafm.Core.State;

namespace Lafm.App.Services;

public sealed class SessionStateCoordinator
{
    public void Restore(
        AppSessionState sessionState,
        HashSet<string> stagedCopyFolders,
        Dictionary<string, string> nasParentOverrides,
        UndoService undoService,
        Action updateStagedCopySummary,
        Action<string> setScheduledCopySummary,
        Action<string> setRenameQueueSummary,
        Action<string?> setLastPcSelectedPath,
        Action<string?> setLastNasSelectedPath)
    {
        foreach (var folder in sessionState.StagedCopyFolders)
            stagedCopyFolders.Add(NormalizeFolderKey(folder));

        foreach (var (source, nasParent) in sessionState.NasParentOverridesBySource)
            nasParentOverrides[NormalizeFolderKey(source)] = nasParent;

        setLastPcSelectedPath(sessionState.LastPcSelectedPath);
        setLastNasSelectedPath(sessionState.LastNasSelectedPath);
        undoService.LoadHistory(sessionState.RenameHistory.Where(h => !h.WasUndone).Select(h => h.Batch));

        if (sessionState.ScheduledCopyAtLocal is { } scheduledAt)
            setScheduledCopySummary($"Scheduled copy: {scheduledAt:g}");

        var pendingRenames = sessionState.RenameQueue.Count(q => q.Status == QueueItemStatus.Pending);
        if (pendingRenames > 0)
            setRenameQueueSummary($"Rename queue: {pendingRenames} pending");

        updateStagedCopySummary();
    }

    public void Save(
        AppSessionState sessionState,
        HashSet<string> stagedCopyFolders,
        Dictionary<string, string> nasParentOverrides,
        string? lastPcSelectedPath,
        string? lastNasSelectedPath,
        UndoService undoService,
        DateTime? scheduledCopyAtLocal,
        AppStateStore stateStore)
    {
        sessionState.StagedCopyFolders = stagedCopyFolders.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
        sessionState.NasParentOverridesBySource = new Dictionary<string, string>(nasParentOverrides, StringComparer.OrdinalIgnoreCase);
        sessionState.LastPcSelectedPath = lastPcSelectedPath;
        sessionState.LastNasSelectedPath = lastNasSelectedPath;
        sessionState.ScheduledCopyAtLocal = scheduledCopyAtLocal;
        sessionState.RenameHistory = undoService.History
            .Select(batch => new RenameHistoryEntry { Batch = batch, AppliedAt = batch.AppliedAt })
            .ToList();
        stateStore.Save(sessionState);
    }

    public static string NormalizeFolderKey(string path) =>
        path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
