using Lafm.Core.Media;
using Lafm.Core.Rename;
using Lafm.Core.Settings;

namespace Lafm.Core.Subtitles;

public sealed class SubtitleRelocateService
{
    public RenamePlan BuildPlan(string videoPath, AppSettings settings)
    {
        var mediaFolder = Path.GetDirectoryName(videoPath);
        if (mediaFolder is null)
            return EmptyPlan(Path.GetFileName(videoPath));

        var candidates = SubtitleSidecarLocator.FindRelocateCandidatesForFolder(mediaFolder, settings)
            .Where(c => RenamePathOperations.PathsEqualIgnoreCase(c.VideoPath, videoPath))
            .ToList();

        return BuildPlanFromCandidates(
            $"Move subtitles for {Path.GetFileName(videoPath)}",
            mediaFolder,
            settings,
            candidates);
    }

    public RenamePlan BuildPlanForFolder(string containerPath, AppSettings settings)
    {
        var candidates = CollectCandidates(containerPath, settings);
        var folderName = Path.GetFileName(containerPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return BuildPlanFromCandidates($"Move subtitles in {folderName}", containerPath, settings, candidates);
    }

    public void Execute(RenamePlan plan)
    {
        var sourceDirectories = new List<string>();
        foreach (var item in plan.Items.Where(i => i.Severity != RenamePlanSeverity.Conflict))
        {
            var sourceDir = Path.GetDirectoryName(item.OldFullPath);
            if (!string.IsNullOrEmpty(sourceDir))
                sourceDirectories.Add(sourceDir);

            RenamePathOperations.Move(item.OldFullPath, item.NewFullPath);
        }

        TryDeleteEmptiedSubtitleFolders(sourceDirectories);
    }

    private static void TryDeleteEmptiedSubtitleFolders(IEnumerable<string> sourceDirectories)
    {
        foreach (var dir in sourceDirectories
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(d => d.Length))
        {
            if (!TryFindSubtitleContainerFolder(dir, out var container))
                continue;

            var stopAt = Directory.GetParent(container)?.FullName;
            if (stopAt is null)
                continue;

            FolderCleanupService.TryDeleteEmptyDirectoryTree(dir, stopAt);
        }
    }

    private static bool TryFindSubtitleContainerFolder(string path, out string container)
    {
        container = string.Empty;
        var current = path;
        while (current is not null)
        {
            if (SubtitleSidecarLocator.IsSubtitleContainerFolderName(Path.GetFileName(current)))
            {
                container = current;
                return true;
            }

            current = Directory.GetParent(current)?.FullName;
        }

        return false;
    }

    private static List<SubtitleRelocateCandidate> CollectCandidates(string containerPath, AppSettings settings)
    {
        var seenSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var candidates = new List<SubtitleRelocateCandidate>();

        foreach (var mediaFolder in GetMediaFoldersToScan(containerPath, settings))
        {
            foreach (var candidate in SubtitleSidecarLocator.FindRelocateCandidatesForFolder(mediaFolder, settings))
            {
                if (!seenSources.Add(candidate.SourcePath))
                    continue;

                candidates.Add(candidate);
            }
        }

        return candidates;
    }

    private static IEnumerable<string> GetMediaFoldersToScan(string containerPath, AppSettings settings)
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

    private static RenamePlan EmptyPlan(string title) =>
        new()
        {
            Title = title,
            Warnings = ["Subtitle files will be moved next to the video and renamed to match the video file."]
        };

    private static RenamePlan BuildPlanFromCandidates(
        string title,
        string mediaFolder,
        AppSettings settings,
        IReadOnlyList<SubtitleRelocateCandidate> candidates)
    {
        var plan = new RenamePlan
        {
            Title = title,
            Warnings =
            [
                "Subtitle files will be moved next to the video and renamed to match the video file."
            ]
        };

        foreach (var candidate in candidates)
        {
            if (RenamePathOperations.PathsEqualIgnoreCase(candidate.SourcePath, candidate.TargetPath))
                continue;

            var item = new RenamePlanItem
            {
                OldFullPath = candidate.SourcePath,
                NewFullPath = candidate.TargetPath,
                Severity = File.Exists(candidate.TargetPath) ? RenamePlanSeverity.Conflict : RenamePlanSeverity.Info,
                Message = File.Exists(candidate.TargetPath) ? "Target already exists" : string.Empty
            };

            if (File.Exists(candidate.TargetPath))
                plan.Conflicts.Add($"Target already exists: {candidate.TargetPath}");

            plan.Items.Add(item);
        }

        var unassigned = CountUnassignedInScope(mediaFolder, settings);
        if (unassigned > 0)
            plan.Warnings.Add($"{unassigned} subtitle file(s) in subfolders could not be matched to a video and were skipped.");

        return plan;
    }

    private static int CountUnassignedInScope(string containerPath, AppSettings settings)
    {
        var total = 0;
        foreach (var mediaFolder in GetMediaFoldersToScan(containerPath, settings))
            total += SubtitleSidecarLocator.CountUnassignedMisplacedSubtitles(mediaFolder, settings);

        return total;
    }
}
