using Lafm.Core.Media;
using Lafm.Core.Settings;
using Lafm.Core.State;

namespace Lafm.Core.Rename;

public sealed class RenameQueueWorkflowService
{
    private readonly RenameWorkflowService _renameWorkflow = new();

    public RenamePlan BuildPlanForQueueItem(RenameQueueItem item, AppSettings settings)
    {
        if (!Directory.Exists(item.SourcePath))
            return new RenamePlan { Title = "Missing source", Conflicts = { "Source folder no longer exists." } };

        var kind = MediaItemDetector.ClassifyPath(item.SourcePath, settings);
        if (kind == MediaSelectionKind.MovieFolder
            && MediaItemDetector.IsMovieCollectionFolder(item.SourcePath, settings))
        {
            return BuildCollectionPlan(item);
        }

        if (kind == MediaSelectionKind.None
            && MediaItemDetector.IsMovieContainerFolder(item.SourcePath, settings))
        {
            return _renameWorkflow.PlanShowFolderRename(item.SourcePath, item.ProposedName);
        }

        return kind switch
        {
            MediaSelectionKind.MovieFolder => _renameWorkflow.PlanMovieRename(item.SourcePath, item.ProposedName, settings),
            MediaSelectionKind.ShowFolder => _renameWorkflow.PlanShowFolderRename(item.SourcePath, item.ProposedName),
            MediaSelectionKind.SeasonFolder => _renameWorkflow.PlanSeasonRename(
                item.SourcePath,
                item.ProposedName,
                item.EpisodeRenames,
                settings),
            _ => new RenamePlan { Title = "Unsupported", Conflicts = { "Unsupported media folder." } }
        };
    }

    public RenameQueueApplyResult ApplyPending(IReadOnlyList<RenameQueueItem> queue, AppSettings settings)
    {
        var result = new RenameQueueApplyResult();
        var pending = queue.Where(q => q.Status == QueueItemStatus.Pending).ToList();
        result.AttemptedCount = pending.Count;

        foreach (var item in pending)
        {
            if (!Directory.Exists(item.SourcePath))
            {
                item.Status = QueueItemStatus.Failed;
                result.FailedCount++;
                continue;
            }

            item.Status = QueueItemStatus.Running;
            var plan = BuildPlanForQueueItem(item, settings);
            item.PlannedItems = plan.Items;

            if (!plan.HasApplicableRenames)
            {
                item.Status = QueueItemStatus.Failed;
                result.FailedCount++;
                continue;
            }

            var renameResult = _renameWorkflow.ExecutePlan(plan);
            if (renameResult.Success)
            {
                item.Status = QueueItemStatus.Completed;
                result.SucceededCount++;
                if (renameResult.Batch is not null)
                    result.Batches.Add(renameResult.Batch);
            }
            else
            {
                item.Status = QueueItemStatus.Failed;
                result.FailedCount++;
            }
        }

        return result;
    }

    private static RenamePlan BuildCollectionPlan(RenameQueueItem item)
    {
        if (item.PlannedItems.Count == 0)
            return new RenamePlan { Title = "Rename movies in collection", Conflicts = { "No planned renames for collection." } };

        return new RenamePlan
        {
            Title = "Rename movies in collection",
            Items = item.PlannedItems
                .Select(i => new RenamePlanItem
                {
                    OldFullPath = i.OldFullPath,
                    NewFullPath = i.NewFullPath,
                    Severity = i.Severity,
                    Message = i.Message
                })
                .ToList()
        };
    }
}

public sealed class RenameQueueApplyResult
{
    public int AttemptedCount { get; set; }
    public int SucceededCount { get; set; }
    public int FailedCount { get; set; }
    public List<RenameBatch> Batches { get; } = [];
}
