using Lafm.Core.Naming;
using Lafm.Core.Rename;
using Lafm.Core.Settings;

namespace Lafm.Core.Media;

public enum FolderCleanupLayout
{
    SingleMovie,
    FlatCollection,
    NestedDump
}

public sealed record FolderCleanupScope(
    string CleanupRoot,
    FolderCleanupLayout Layout,
    IReadOnlyList<string> VideoPaths,
    IReadOnlyList<string> ShellPathsToDelete);

public sealed class FolderCleanupService
{
    private readonly RenameService _renameService = new();

    public FolderCleanupScope ResolveScope(string selectedPath, AppSettings settings)
    {
        var cleanupRoot = ResolveCleanupRoot(selectedPath, settings);
        var layout = DetectLayout(cleanupRoot, settings);
        var videos = CollectVideos(cleanupRoot, layout, settings);
        var shells = CollectShellPaths(cleanupRoot, layout, settings);
        return new FolderCleanupScope(cleanupRoot, layout, videos, shells);
    }

    public RenamePlan BuildPlan(string selectedPath, AppSettings settings)
    {
        var scope = ResolveScope(selectedPath, settings);
        return BuildPlan(scope, settings);
    }

    public RenamePlan BuildPlan(FolderCleanupScope scope, AppSettings settings)
    {
        var folderName = Path.GetFileName(scope.CleanupRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var plan = new RenamePlan
        {
            Title = $"Clean up folder: {folderName}",
            Warnings =
            [
                "Movies will be moved into their own subfolders with subtitle files colocated next to each video."
            ]
        };

        if (scope.VideoPaths.Count == 0)
        {
            plan.Warnings.Add("No movie videos were found in this folder.");
            return plan;
        }

        var postMoveVideos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var reservedTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var needsWrap = scope.Layout is FolderCleanupLayout.FlatCollection or FolderCleanupLayout.NestedDump;

        foreach (var video in scope.VideoPaths)
        {
            var fileName = Path.GetFileName(video);
            var folderNameForVideo = PathSanitizer.CapitalizeFirstLetter(
                PathSanitizer.SanitizeFileName(Path.GetFileNameWithoutExtension(fileName)));
            var targetFolder = scope.Layout == FolderCleanupLayout.SingleMovie
                ? scope.CleanupRoot
                : Path.Combine(scope.CleanupRoot, folderNameForVideo);
            var targetVideo = Path.Combine(targetFolder, fileName);
            var currentFolder = Path.GetDirectoryName(video)!;

            if (needsWrap || !RenamePathOperations.PathsEqualIgnoreCase(currentFolder, targetFolder))
            {
                if (Directory.Exists(targetFolder)
                    && !RenamePathOperations.PathsEqualIgnoreCase(currentFolder, targetFolder))
                {
                    AddConflict(plan, video, targetVideo, $"Target folder already exists: {folderNameForVideo}");
                    continue;
                }

                if (File.Exists(targetVideo) && !RenamePathOperations.PathsEqualIgnoreCase(video, targetVideo))
                {
                    AddConflict(plan, video, targetVideo, $"Target already exists: {fileName}");
                    continue;
                }

                foreach (var pair in GetVideoAndColocatedSidecarMoves(video, targetFolder, settings))
                    AddInfo(plan, pair);
            }

            postMoveVideos[video] = targetVideo;
        }

        if (!needsWrap)
        {
            foreach (var candidate in SubtitleSidecarLocator.FindRelocateCandidatesForFolder(scope.CleanupRoot, settings))
                AddRelocateCandidate(plan, candidate, reservedTargets);
        }
        else
        {
            foreach (var video in scope.VideoPaths)
            {
                if (!postMoveVideos.TryGetValue(video, out var mappedVideo))
                    continue;

                var mediaFolder = Path.GetDirectoryName(video)!;
                foreach (var candidate in SubtitleSidecarLocator.FindRelocateCandidatesForFolder(mediaFolder, settings))
                {
                    if (!RenamePathOperations.PathsEqualIgnoreCase(candidate.VideoPath, video))
                        continue;

                    var relocated = new SubtitleRelocateCandidate(
                        mappedVideo,
                        candidate.SourcePath,
                        SubtitleSidecarLocator.BuildUniqueRelocateTargetPath(
                            mappedVideo,
                            candidate.SourcePath,
                            reservedTargets));
                    AddRelocateCandidate(plan, relocated, reservedTargets);
                }
            }

            var containerSubtitles = SubtitleSidecarLocator.FindSubtitleFilesInContainers(scope.CleanupRoot, settings);
            foreach (var source in containerSubtitles)
            {
                if (plan.Items.Any(i => RenamePathOperations.PathsEqualIgnoreCase(i.OldFullPath, source)))
                    continue;

                var video = SubtitleSidecarLocator.TryAssignVideo(
                    source,
                    scope.VideoPaths,
                    scope.CleanupRoot,
                    settings);
                if (video is null || !postMoveVideos.TryGetValue(video, out var mappedVideo))
                    continue;

                var target = SubtitleSidecarLocator.BuildUniqueRelocateTargetPath(
                    mappedVideo,
                    source,
                    reservedTargets);
                if (RenamePathOperations.PathsEqualIgnoreCase(source, target))
                    continue;

                AddRelocateCandidate(
                    plan,
                    new SubtitleRelocateCandidate(mappedVideo, source, target),
                    reservedTargets);
            }

            var assignedSources = new HashSet<string>(
                plan.Items.Select(i => i.OldFullPath),
                StringComparer.OrdinalIgnoreCase);
            var unassigned = CountUnassignedContainerSubtitles(scope, settings, assignedSources);
            if (unassigned > 0)
            {
                plan.Warnings.Add(
                    $"{unassigned} subtitle file(s) in subtitle folders could not be matched to a video and were skipped.");
            }
        }

        return plan;
    }

    public RenameResult Execute(RenamePlan plan, FolderCleanupScope scope)
    {
        var result = _renameService.ExecutePlan(plan);
        if (!result.Success)
            return result;

        foreach (var shell in scope.ShellPathsToDelete)
            TryDeleteEmptyDirectoryTree(shell, scope.CleanupRoot);

        return result;
    }

    public static string ResolveCleanupRoot(string selectedPath, AppSettings settings)
    {
        if (TryGetNestedMovieDumpParent(selectedPath, settings, out var parent))
            return parent;

        return selectedPath;
    }

    public static bool TryGetNestedMovieDump(
        string parent,
        AppSettings settings,
        out IReadOnlyList<string> dumpFolders,
        out IReadOnlyList<string> subtitleFolders)
    {
        dumpFolders = [];
        subtitleFolders = [];

        if (!Directory.Exists(parent))
            return false;

        var dumps = new List<string>();
        var subs = new List<string>();
        foreach (var dir in Directory.GetDirectories(parent))
        {
            var name = Path.GetFileName(dir);
            if (SubtitleSidecarLocator.IsSubtitleContainerFolderName(name))
                subs.Add(dir);
            else if (MediaItemDetector.IsMovieCollectionFolder(dir, settings))
                dumps.Add(dir);
        }

        if (dumps.Count == 0 || subs.Count == 0)
            return false;

        dumpFolders = dumps;
        subtitleFolders = subs;
        return true;
    }

    private static bool TryGetNestedMovieDumpParent(string selectedPath, AppSettings settings, out string parent)
    {
        parent = string.Empty;
        if (!MediaItemDetector.IsMovieCollectionFolder(selectedPath, settings))
            return false;

        var candidateParent = Directory.GetParent(selectedPath)?.FullName;
        if (candidateParent is null)
            return false;

        if (!TryGetNestedMovieDump(candidateParent, settings, out _, out _))
            return false;

        parent = candidateParent;
        return true;
    }

    private static FolderCleanupLayout DetectLayout(string cleanupRoot, AppSettings settings)
    {
        if (TryGetNestedMovieDump(cleanupRoot, settings, out _, out _))
            return FolderCleanupLayout.NestedDump;

        if (MediaItemDetector.IsMovieCollectionFolder(cleanupRoot, settings))
            return FolderCleanupLayout.FlatCollection;

        return FolderCleanupLayout.SingleMovie;
    }

    private static IReadOnlyList<string> CollectVideos(
        string cleanupRoot,
        FolderCleanupLayout layout,
        AppSettings settings)
    {
        if (layout == FolderCleanupLayout.NestedDump
            && TryGetNestedMovieDump(cleanupRoot, settings, out var dumps, out _))
        {
            return dumps
                .SelectMany(d => MediaItemDetector.GetMovieVideoFiles(d, settings))
                .OrderBy(v => v, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        return MediaItemDetector.GetMovieVideoFiles(cleanupRoot, settings);
    }

    private static IReadOnlyList<string> CollectShellPaths(
        string cleanupRoot,
        FolderCleanupLayout layout,
        AppSettings settings)
    {
        var shells = new List<string>();

        if (layout == FolderCleanupLayout.NestedDump
            && TryGetNestedMovieDump(cleanupRoot, settings, out var dumps, out var nestedSubs))
        {
            shells.AddRange(dumps);
            shells.AddRange(nestedSubs);
        }
        else
        {
            shells.AddRange(GetDirectSubtitleContainerFolders(cleanupRoot));
        }

        return shells.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static IEnumerable<string> GetDirectSubtitleContainerFolders(string parent)
    {
        if (!Directory.Exists(parent))
            yield break;

        foreach (var dir in Directory.GetDirectories(parent))
        {
            if (SubtitleSidecarLocator.IsSubtitleContainerFolderName(Path.GetFileName(dir)))
                yield return dir;
        }
    }

    private static int CountUnassignedContainerSubtitles(
        FolderCleanupScope scope,
        AppSettings settings,
        ISet<string> assignedSources)
    {
        if (scope.Layout != FolderCleanupLayout.NestedDump)
            return 0;

        return SubtitleSidecarLocator.FindSubtitleFilesInContainers(scope.CleanupRoot, settings)
            .Count(source => !assignedSources.Contains(source)
                && SubtitleSidecarLocator.TryAssignVideo(
                    source,
                    scope.VideoPaths,
                    scope.CleanupRoot,
                    settings) is null);
    }

    private static IEnumerable<RenamePair> GetVideoAndColocatedSidecarMoves(
        string videoPath,
        string targetFolder,
        AppSettings settings)
    {
        var folder = Path.GetDirectoryName(videoPath)!;
        var fileName = Path.GetFileName(videoPath);
        var targetVideo = Path.Combine(targetFolder, fileName);
        var stem = Path.GetFileNameWithoutExtension(videoPath);

        if (RenamePathOperations.NeedsRename(videoPath, targetVideo))
            yield return new RenamePair(videoPath, targetVideo);

        if (!Directory.Exists(folder))
            yield break;

        foreach (var file in Directory.GetFiles(folder))
        {
            if (RenamePathOperations.PathsEqualIgnoreCase(file, videoPath))
                continue;

            var sidecarName = Path.GetFileName(file);
            if (!sidecarName.StartsWith(stem, StringComparison.OrdinalIgnoreCase))
                continue;

            if (!MediaItemDetector.IsSidecarFile(file, settings))
                continue;

            var newPath = Path.Combine(targetFolder, sidecarName);
            if (RenamePathOperations.NeedsRename(file, newPath))
                yield return new RenamePair(file, newPath);
        }
    }

    private static void AddRelocateCandidate(
        RenamePlan plan,
        SubtitleRelocateCandidate candidate,
        ISet<string> reservedTargets)
    {
        if (RenamePathOperations.PathsEqualIgnoreCase(candidate.SourcePath, candidate.TargetPath))
            return;

        if (File.Exists(candidate.TargetPath))
        {
            AddConflict(
                plan,
                candidate.SourcePath,
                candidate.TargetPath,
                $"Target already exists: {Path.GetFileName(candidate.TargetPath)}");
            return;
        }

        reservedTargets.Add(candidate.TargetPath);
        AddInfo(plan, new RenamePair(candidate.SourcePath, candidate.TargetPath));
    }

    private static void AddInfo(RenamePlan plan, RenamePair pair)
    {
        if (!RenamePathOperations.NeedsRename(pair.OldFullPath, pair.NewFullPath))
            return;

        plan.Items.Add(new RenamePlanItem
        {
            OldFullPath = pair.OldFullPath,
            NewFullPath = pair.NewFullPath
        });
    }

    private static void AddConflict(RenamePlan plan, string oldPath, string newPath, string message)
    {
        plan.Conflicts.Add(message);
        plan.Items.Add(new RenamePlanItem
        {
            OldFullPath = oldPath,
            NewFullPath = newPath,
            Severity = RenamePlanSeverity.Conflict,
            Message = message
        });
    }

    internal static void TryDeleteEmptyDirectoryTree(string path, string stopAt)
    {
        if (!Directory.Exists(path))
            return;

        var normalizedPath = Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var normalizedStop = Path.GetFullPath(stopAt.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.Equals(normalizedPath, normalizedStop, StringComparison.OrdinalIgnoreCase))
            return;

        foreach (var child in Directory.GetDirectories(path))
            TryDeleteEmptyDirectoryTree(child, stopAt);

        if (!Directory.Exists(path) || Directory.EnumerateFileSystemEntries(path).Any())
            return;

        Directory.Delete(path);

        var parent = Directory.GetParent(path)?.FullName;
        if (parent is not null
            && !string.Equals(
                Path.GetFullPath(parent.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
                normalizedStop,
                StringComparison.OrdinalIgnoreCase))
        {
            TryDeleteEmptyDirectoryTree(parent, stopAt);
        }
    }
}
