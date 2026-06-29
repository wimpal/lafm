namespace Lafm.Core.Rename;

public static class RenamePlanMerger
{
    public static RenamePlan Merge(RenamePlan primary, RenamePlan supplemental)
    {
        var merged = new RenamePlan
        {
            Title = primary.Title,
            Items = [.. primary.Items],
            Warnings = [.. primary.Warnings, .. supplemental.Warnings],
            Conflicts = [.. primary.Conflicts, .. supplemental.Conflicts]
        };

        foreach (var item in supplemental.Items)
        {
            if (merged.Items.Any(i =>
                    RenamePathOperations.PathsEqualIgnoreCase(i.OldFullPath, item.OldFullPath)
                    && RenamePathOperations.PathsEqualIgnoreCase(i.NewFullPath, item.NewFullPath)))
            {
                continue;
            }

            merged.Items.Add(item);
        }

        return merged;
    }

    public static void InsertRelocateBeforeFolderMoves(RenamePlan plan, IReadOnlyList<RenamePlanItem> relocateItems)
    {
        if (relocateItems.Count == 0)
            return;

        var folderMoveIndex = plan.Items.FindIndex(i => Directory.Exists(i.OldFullPath));
        if (folderMoveIndex < 0)
        {
            plan.Items.AddRange(relocateItems);
            return;
        }

        plan.Items.InsertRange(folderMoveIndex, relocateItems);
    }
}
