using Lafm.Core.Media;
using Lafm.Core.Settings;
using Lafm.Core.State;

namespace Lafm.Core.State;

public static class SessionPathUpdater
{
    public static void RemapPath(
        string oldPath,
        string newPath,
        AppSessionState session,
        AppSettings settings,
        ISet<string>? stagedCopyFolders = null,
        IDictionary<string, string>? nasParentOverrides = null)
    {
        var oldNormalized = MediaPathGuard.Normalize(oldPath);
        var newNormalized = MediaPathGuard.Normalize(newPath);

        session.LastPcSelectedPath = RemapStoredPath(session.LastPcSelectedPath, oldNormalized, newNormalized);
        session.LastNasSelectedPath = RemapStoredPath(session.LastNasSelectedPath, oldNormalized, newNormalized);

        session.StagedCopyFolders = RemapPathList(session.StagedCopyFolders, oldNormalized, newNormalized);
        session.NasParentOverridesBySource = RemapDictionary(session.NasParentOverridesBySource, oldNormalized, newNormalized);
        session.RenameQueue = RemapRenameQueue(session.RenameQueue, oldNormalized, newNormalized);
        session.TransferQueue = RemapTransferQueue(session.TransferQueue, oldNormalized, newNormalized);
        settings.SubtitleMissingIgnorePaths = RemapPathList(settings.SubtitleMissingIgnorePaths, oldNormalized, newNormalized);

        if (stagedCopyFolders is not null)
            RemapInMemorySet(stagedCopyFolders, oldNormalized, newNormalized);

        if (nasParentOverrides is not null)
            RemapInMemoryDictionary(nasParentOverrides, oldNormalized, newNormalized);
    }

    public static void RemoveUnderPath(
        string deletedPath,
        AppSessionState session,
        AppSettings settings,
        ISet<string>? stagedCopyFolders = null,
        IDictionary<string, string>? nasParentOverrides = null)
    {
        var normalized = MediaPathGuard.Normalize(deletedPath);

        if (IsUnderOrEqual(session.LastPcSelectedPath, normalized))
            session.LastPcSelectedPath = null;

        if (IsUnderOrEqual(session.LastNasSelectedPath, normalized))
            session.LastNasSelectedPath = null;

        session.StagedCopyFolders = RemoveUnder(session.StagedCopyFolders, normalized);
        session.NasParentOverridesBySource = RemoveUnder(session.NasParentOverridesBySource, normalized);
        session.RenameQueue = session.RenameQueue
            .Where(item => !IsUnderOrEqual(item.SourcePath, normalized))
            .Select(item => new RenameQueueItem
            {
                SourcePath = item.SourcePath,
                ProposedName = item.ProposedName,
                Status = item.Status,
                PlannedItems = RemapPlannedItems(item.PlannedItems, normalized)
            })
            .ToList();
        session.TransferQueue = session.TransferQueue
            .Where(item => !IsUnderOrEqual(item.SourcePath, normalized))
            .ToList();
        settings.SubtitleMissingIgnorePaths = RemoveUnder(settings.SubtitleMissingIgnorePaths, normalized);

        if (stagedCopyFolders is not null)
        {
            foreach (var path in stagedCopyFolders.Where(p => IsUnderOrEqual(p, normalized)).ToList())
                stagedCopyFolders.Remove(path);
        }

        if (nasParentOverrides is not null)
        {
            foreach (var key in nasParentOverrides.Keys.Where(k => IsUnderOrEqual(k, normalized)).ToList())
                nasParentOverrides.Remove(key);
        }
    }

    private static string? RemapStoredPath(string? path, string oldPrefix, string? newPrefix)
    {
        if (string.IsNullOrWhiteSpace(path))
            return path;

        var normalized = MediaPathGuard.Normalize(path);
        if (string.Equals(normalized, oldPrefix, StringComparison.OrdinalIgnoreCase))
            return newPrefix;

        if (MediaPathGuard.IsDescendantOf(normalized, oldPrefix) && newPrefix is not null)
            return newPrefix + normalized[oldPrefix.Length..];

        return path;
    }

    private static List<string> RemapPathList(IEnumerable<string> paths, string oldPrefix, string newPrefix) =>
        paths.Select(path => RemapStoredPath(path, oldPrefix, newPrefix) ?? path)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static Dictionary<string, string> RemapDictionary(
        Dictionary<string, string> source,
        string oldPrefix,
        string newPrefix)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in source)
        {
            var newKey = RemapStoredPath(key, oldPrefix, newPrefix) ?? key;
            var newValue = RemapStoredPath(value, oldPrefix, newPrefix) ?? value;
            result[newKey] = newValue;
        }

        return result;
    }

    private static List<RenameQueueItem> RemapRenameQueue(
        IEnumerable<RenameQueueItem> queue,
        string oldPrefix,
        string newPrefix) =>
        queue.Select(item => new RenameQueueItem
        {
            SourcePath = RemapStoredPath(item.SourcePath, oldPrefix, newPrefix) ?? item.SourcePath,
            ProposedName = item.ProposedName,
            Status = item.Status,
            PlannedItems = item.PlannedItems
                .Select(planItem => new Rename.RenamePlanItem
                {
                    OldFullPath = RemapStoredPath(planItem.OldFullPath, oldPrefix, newPrefix) ?? planItem.OldFullPath,
                    NewFullPath = RemapStoredPath(planItem.NewFullPath, oldPrefix, newPrefix) ?? planItem.NewFullPath,
                    Severity = planItem.Severity,
                    Message = planItem.Message
                })
                .ToList()
        }).ToList();

    private static List<TransferQueueItem> RemapTransferQueue(
        IEnumerable<TransferQueueItem> queue,
        string oldPrefix,
        string newPrefix) =>
        queue.Select(item => new TransferQueueItem
        {
            SourcePath = RemapStoredPath(item.SourcePath, oldPrefix, newPrefix) ?? item.SourcePath,
            Status = item.Status,
            Error = item.Error
        }).ToList();

    private static List<Rename.RenamePlanItem> RemapPlannedItems(
        IEnumerable<Rename.RenamePlanItem> items,
        string deletedPrefix) =>
        items.Where(item =>
                !IsUnderOrEqual(item.OldFullPath, deletedPrefix)
                && !IsUnderOrEqual(item.NewFullPath, deletedPrefix))
            .ToList();

    private static void RemapInMemorySet(ISet<string> set, string oldPrefix, string newPrefix)
    {
        var replacements = set
            .Select(path => (Old: path, New: RemapStoredPath(path, oldPrefix, newPrefix)))
            .Where(pair => pair.New is not null && !string.Equals(pair.Old, pair.New, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var (old, _) in replacements)
            set.Remove(old);

        foreach (var (_, newPath) in replacements)
            set.Add(newPath!);
    }

    private static void RemapInMemoryDictionary(IDictionary<string, string> map, string oldPrefix, string newPrefix)
    {
        var entries = map.ToList();
        map.Clear();
        foreach (var (key, value) in entries)
        {
            var newKey = RemapStoredPath(key, oldPrefix, newPrefix) ?? key;
            var newValue = RemapStoredPath(value, oldPrefix, newPrefix) ?? value;
            map[newKey] = newValue;
        }
    }

    private static List<string> RemoveUnder(IEnumerable<string> paths, string deletedPrefix) =>
        paths.Where(path => !IsUnderOrEqual(path, deletedPrefix)).ToList();

    private static Dictionary<string, string> RemoveUnder(Dictionary<string, string> source, string deletedPrefix)
    {
        return source
            .Where(pair => !IsUnderOrEqual(pair.Key, deletedPrefix))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsUnderOrEqual(string? path, string prefix)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        var normalized = MediaPathGuard.Normalize(path);
        return string.Equals(normalized, prefix, StringComparison.OrdinalIgnoreCase)
            || MediaPathGuard.IsDescendantOf(normalized, prefix);
    }
}
