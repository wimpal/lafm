using Lafm.Core.Media;
using Lafm.Core.Settings;
using Lafm.Core.Subtitles;

namespace Lafm.Core.Rename;

public sealed class RenameWorkflowService
{
    private readonly RenameService _renameService = new();
    private readonly SubtitleRelocateService _subtitleRelocateService = new();

    public RenamePlan PlanMovieRename(string movieFolderPath, string newBaseName, AppSettings settings, bool includeSubtitleRelocate = true)
    {
        var plan = _renameService.PlanMovieRename(movieFolderPath, newBaseName, settings);
        if (!includeSubtitleRelocate)
            return plan;

        return AppendSubtitleRelocateForRename(plan, movieFolderPath, settings);
    }

    public RenamePlan PlanSeasonRename(
        string seasonFolderPath,
        string? newSeasonFolderName,
        IReadOnlyList<SeasonEpisodeRename> episodes,
        AppSettings settings,
        bool includeSubtitleRelocate = true)
    {
        var plan = _renameService.PlanSeasonRename(seasonFolderPath, newSeasonFolderName, episodes, settings);
        if (!includeSubtitleRelocate)
            return plan;

        return AppendSubtitleRelocateForRename(plan, seasonFolderPath, settings);
    }

    public RenamePlan PlanMovieCollectionRename(
        string collectionFolderPath,
        string? newCollectionFolderName,
        IReadOnlyList<SeasonEpisodeRename> movies,
        AppSettings settings,
        bool includeSubtitleRelocate = true)
    {
        var plan = _renameService.PlanMovieCollectionRename(collectionFolderPath, newCollectionFolderName, movies, settings);
        if (!includeSubtitleRelocate)
            return plan;

        return AppendSubtitleRelocateForRename(plan, collectionFolderPath, settings);
    }

    public RenamePlan PlanLooseMovieWrapToFolder(string videoPath, AppSettings settings) =>
        _renameService.PlanLooseMovieWrapToFolder(videoPath, settings);

    public RenamePlan PlanLooseMovieWrapToFolder(IReadOnlyList<string> videoPaths, AppSettings settings) =>
        _renameService.PlanLooseMovieWrapToFolder(videoPaths, settings);

    public RenameResult ExecutePlan(RenamePlan plan) => _renameService.ExecutePlan(plan);

    public RenamePlan PlanShowFolderRename(string showFolderPath, string newFolderName) =>
        _renameService.PlanShowFolderRename(showFolderPath, newFolderName);

    private RenamePlan AppendSubtitleRelocateForRename(RenamePlan renamePlan, string containerPath, AppSettings settings)
    {
        var pathMap = BuildPathMap(renamePlan);
        var relocatePlan = BuildPostRenameRelocatePlan(containerPath, pathMap, settings);
        if (relocatePlan.Items.Count == 0)
            return renamePlan;

        var merged = RenamePlanMerger.Merge(renamePlan, relocatePlan);
        var relocateItems = relocatePlan.Items
            .Where(i => i.Severity != RenamePlanSeverity.Conflict)
            .ToList();
        merged.Items.RemoveAll(i => relocateItems.Any(r =>
            RenamePathOperations.PathsEqualIgnoreCase(r.OldFullPath, i.OldFullPath)));
        RenamePlanMerger.InsertRelocateBeforeFolderMoves(merged, relocateItems);
        return merged;
    }

    private static Dictionary<string, string> BuildPathMap(RenamePlan plan)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in plan.Items.Where(i => i.Severity != RenamePlanSeverity.Conflict))
            map[item.OldFullPath] = item.NewFullPath;

        return map;
    }

    private RenamePlan BuildPostRenameRelocatePlan(
        string containerPath,
        IReadOnlyDictionary<string, string> pathMap,
        AppSettings settings)
    {
        var plan = new RenamePlan
        {
            Title = "Relocate subtitles",
            Warnings =
            [
                "Misplaced subtitle files will be moved next to the video and renamed to match."
            ]
        };

        var candidates = CollectRelocateCandidates(containerPath, settings);
        foreach (var candidate in candidates)
        {
            var videoPath = pathMap.TryGetValue(candidate.VideoPath, out var mappedVideo)
                ? mappedVideo
                : candidate.VideoPath;
            var target = SubtitleSidecarLocator.BuildRelocateTargetPath(videoPath, candidate.SourcePath);
            if (RenamePathOperations.PathsEqualIgnoreCase(candidate.SourcePath, target))
                continue;

            if (File.Exists(target))
            {
                plan.Conflicts.Add($"Target already exists: {target}");
                plan.Items.Add(new RenamePlanItem
                {
                    OldFullPath = candidate.SourcePath,
                    NewFullPath = target,
                    Severity = RenamePlanSeverity.Conflict,
                    Message = "Target already exists"
                });
                continue;
            }

            plan.Items.Add(new RenamePlanItem
            {
                OldFullPath = candidate.SourcePath,
                NewFullPath = target
            });
        }

        return plan;
    }

    private static List<SubtitleRelocateCandidate> CollectRelocateCandidates(string containerPath, AppSettings settings)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var candidates = new List<SubtitleRelocateCandidate>();
        foreach (var mediaFolder in GetMediaFolders(containerPath, settings))
        {
            foreach (var candidate in SubtitleSidecarLocator.FindRelocateCandidatesForFolder(mediaFolder, settings))
            {
                if (!seen.Add(candidate.SourcePath))
                    continue;

                candidates.Add(candidate);
            }
        }

        return candidates;
    }

    private static IEnumerable<string> GetMediaFolders(string containerPath, AppSettings settings)
    {
        var kind = MediaItemDetector.ClassifyPath(containerPath, settings);
        if (kind is MediaSelectionKind.MovieFolder or MediaSelectionKind.SeasonFolder)
        {
            yield return containerPath;
            yield break;
        }

        if (MediaItemDetector.GetMovieVideoFiles(containerPath, settings).Count > 0
            || MediaItemDetector.HasEpisodeVideos(containerPath, settings))
        {
            yield return containerPath;
        }

        foreach (var (path, childKind) in MediaFolderHealthService.EnumerateDescendantMediaFolders(containerPath, settings))
        {
            if (childKind is MediaSelectionKind.MovieFolder or MediaSelectionKind.SeasonFolder)
                yield return path;
        }
    }
}
