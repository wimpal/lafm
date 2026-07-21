using Lafm.Core.Media;
using Lafm.Core.Naming;
using Lafm.Core.Settings;

namespace Lafm.Core.Rename;

public sealed class RenameService
{
    public RenamePlan PlanMovieRename(
        string movieFolderPath,
        string newBaseName,
        AppSettings settings)
    {
        var plan = new RenamePlan { Title = $"Rename movie to {newBaseName}" };
        if (!Directory.Exists(movieFolderPath))
        {
            plan.Conflicts.Add("Movie folder does not exist.");
            return plan;
        }

        var videoPath = MediaItemDetector.GetPrimaryVideoFile(movieFolderPath, settings);
        if (videoPath is null)
        {
            plan.Conflicts.Add("No video file found in folder.");
            return plan;
        }

        var parent = Directory.GetParent(movieFolderPath)?.FullName;
        if (parent is null)
        {
            plan.Conflicts.Add("Invalid parent path.");
            return plan;
        }

        var newFolderPath = Path.Combine(parent, newBaseName);
        if (Directory.Exists(newFolderPath) && !RenamePathOperations.PathsEqualIgnoreCase(movieFolderPath, newFolderPath))
            AddConflict(plan, movieFolderPath, newFolderPath, $"Target folder already exists: {newBaseName}");

        if (!MediaItemDetector.IsMovieCollectionFolder(movieFolderPath, settings))
        {
            var ext = Path.GetExtension(videoPath);
            var newVideoPath = Path.Combine(movieFolderPath, newBaseName + ext);
            if (File.Exists(newVideoPath) && !RenamePathOperations.PathsEqualIgnoreCase(videoPath, newVideoPath))
                AddConflict(plan, videoPath, newVideoPath, $"Target file already exists: {newBaseName}{ext}");

            foreach (var pair in RenameFilesInFolder(movieFolderPath, videoPath, newBaseName, settings))
                AddInfo(plan, pair);
        }

        if (RenamePathOperations.NeedsRename(movieFolderPath, newFolderPath))
            AddInfo(plan, new RenamePair(movieFolderPath, newFolderPath));

        return plan;
    }

    public RenamePlan PlanLooseMovieWrapToFolder(string videoPath, AppSettings settings)
    {
        var plan = new RenamePlan { Title = "Move movie to own folder" };
        if (!MediaItemDetector.IsLooseMovieFile(videoPath, settings))
        {
            plan.Conflicts.Add("File is not a loose movie in the library root.");
            return plan;
        }

        var moviesRoot = Directory.GetParent(videoPath)!.FullName;
        var fileName = Path.GetFileName(videoPath);
        var folderName = PathSanitizer.CapitalizeFirstLetter(
            PathSanitizer.SanitizeFileName(Path.GetFileNameWithoutExtension(fileName)));

        if (string.IsNullOrWhiteSpace(folderName))
        {
            plan.Conflicts.Add("Could not derive a folder name from the file.");
            return plan;
        }

        var movieFolderPath = Path.Combine(moviesRoot, folderName);
        var newVideoPath = Path.Combine(movieFolderPath, fileName);

        if (Directory.Exists(movieFolderPath))
            AddConflict(plan, videoPath, newVideoPath, $"Target folder already exists: {folderName}");
        else if (File.Exists(newVideoPath) && !RenamePathOperations.PathsEqualIgnoreCase(videoPath, newVideoPath))
            AddConflict(plan, videoPath, newVideoPath, $"Target already exists: {fileName}");

        foreach (var pair in RenameEpisodeFiles(videoPath, fileName, settings, movieFolderPath))
            AddInfo(plan, pair);

        return plan;
    }

    public RenamePlan PlanLooseMovieWrapToFolder(IReadOnlyList<string> videoPaths, AppSettings settings)
    {
        var distinct = videoPaths
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (distinct.Count == 0)
        {
            return new RenamePlan
            {
                Title = "Move movies to own folders",
                Conflicts = ["No movies selected."]
            };
        }

        RenamePlan? merged = null;
        foreach (var path in distinct)
        {
            var single = PlanLooseMovieWrapToFolder(path, settings);
            merged = merged is null ? single : RenamePlanMerger.Merge(merged, single);
        }

        return new RenamePlan
        {
            Title = distinct.Count == 1
                ? "Move movie to own folder"
                : $"Move {distinct.Count} movies to own folders",
            Items = merged!.Items,
            Warnings = merged.Warnings,
            Conflicts = merged.Conflicts
        };
    }

    public RenamePlan PlanShowFolderRename(string showFolderPath, string newFolderName)
    {
        var plan = new RenamePlan { Title = $"Rename series folder to {newFolderName}" };
        if (!Directory.Exists(showFolderPath))
        {
            plan.Conflicts.Add("Show folder does not exist.");
            return plan;
        }

        var parent = Directory.GetParent(showFolderPath)?.FullName;
        if (parent is null)
        {
            plan.Conflicts.Add("Invalid parent path.");
            return plan;
        }

        var newFolderPath = Path.Combine(parent, newFolderName);
        if (Directory.Exists(newFolderPath) && !RenamePathOperations.PathsEqualIgnoreCase(showFolderPath, newFolderPath))
            AddConflict(plan, showFolderPath, newFolderPath, $"Target folder already exists: {newFolderName}");
        else if (RenamePathOperations.NeedsRename(showFolderPath, newFolderPath))
            AddInfo(plan, new RenamePair(showFolderPath, newFolderPath));

        return plan;
    }

    public RenamePlan PlanMovieCollectionRename(
        string collectionFolderPath,
        string? newCollectionFolderName,
        IReadOnlyList<SeasonEpisodeRename> movies,
        AppSettings settings)
    {
        var plan = new RenamePlan { Title = "Rename movies in collection" };
        if (!Directory.Exists(collectionFolderPath))
        {
            plan.Conflicts.Add("Collection folder does not exist.");
            return plan;
        }

        foreach (var movie in movies)
        {
            if (!File.Exists(movie.SourcePath))
            {
                plan.Conflicts.Add($"Movie file not found: {movie.SourcePath}");
                continue;
            }

            var dir = Path.GetDirectoryName(movie.SourcePath)!;
            if (!string.Equals(dir, collectionFolderPath, StringComparison.OrdinalIgnoreCase))
            {
                plan.Conflicts.Add($"Movie file is outside collection folder: {movie.SourcePath}");
                continue;
            }

            if (movie.MoveToOwnSubfolder)
            {
                var folderName = PathSanitizer.CapitalizeFirstLetter(
                    PathSanitizer.SanitizeFileName(Path.GetFileNameWithoutExtension(movie.TargetFileName)));
                var movieFolderPath = Path.Combine(collectionFolderPath, folderName);
                var newVideoPath = Path.Combine(movieFolderPath, movie.TargetFileName);

                if (Directory.Exists(movieFolderPath))
                {
                    AddConflict(plan, movie.SourcePath, newVideoPath, $"Target folder already exists: {folderName}");
                }
                else if (File.Exists(newVideoPath) && !RenamePathOperations.PathsEqualIgnoreCase(movie.SourcePath, newVideoPath))
                {
                    AddConflict(plan, movie.SourcePath, newVideoPath, $"Target already exists: {movie.TargetFileName}");
                }
                else
                {
                    foreach (var pair in RenameEpisodeFiles(movie.SourcePath, movie.TargetFileName, settings, movieFolderPath))
                        AddInfo(plan, pair);
                }
            }
            else
            {
                var newPath = Path.Combine(dir, movie.TargetFileName);
                var hasConflict = false;
                if (File.Exists(newPath) && !RenamePathOperations.PathsEqualIgnoreCase(movie.SourcePath, newPath))
                {
                    AddConflict(plan, movie.SourcePath, newPath, $"Target already exists: {movie.TargetFileName}");
                    hasConflict = true;
                }

                if (!hasConflict)
                {
                    foreach (var pair in RenameEpisodeFiles(movie.SourcePath, movie.TargetFileName, settings))
                        AddInfo(plan, pair);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(newCollectionFolderName))
        {
            var parent = Directory.GetParent(collectionFolderPath)?.FullName;
            if (parent is not null)
            {
                var normalized = PathSanitizer.SanitizeFileName(newCollectionFolderName.Trim());
                var newFolderPath = Path.Combine(parent, normalized);
                if (RenamePathOperations.NeedsRename(collectionFolderPath, newFolderPath))
                {
                    if (Directory.Exists(newFolderPath))
                        AddConflict(plan, collectionFolderPath, newFolderPath, $"Target folder already exists: {normalized}");
                    else
                        AddInfo(plan, new RenamePair(collectionFolderPath, newFolderPath));
                }
            }
        }

        return plan;
    }

    public RenamePlan PlanSeasonRename(
        string seasonFolderPath,
        string? newSeasonFolderName,
        IReadOnlyList<SeasonEpisodeRename> episodes,
        AppSettings settings)
    {
        var plan = new RenamePlan { Title = "Rename season" };
        if (!Directory.Exists(seasonFolderPath))
        {
            plan.Conflicts.Add("Season folder does not exist.");
            return plan;
        }

        foreach (var ep in episodes)
        {
            if (!File.Exists(ep.SourcePath))
            {
                plan.Conflicts.Add($"Episode not found: {ep.SourcePath}");
                continue;
            }

            var dir = Path.GetDirectoryName(ep.SourcePath)!;
            var newPath = Path.Combine(dir, ep.TargetFileName);
            var hasConflict = false;
            if (File.Exists(newPath) && !RenamePathOperations.PathsEqualIgnoreCase(ep.SourcePath, newPath))
            {
                AddConflict(plan, ep.SourcePath, newPath, $"Target already exists: {ep.TargetFileName}");
                hasConflict = true;
            }

            if (!hasConflict)
            {
                foreach (var pair in RenameEpisodeFiles(ep.SourcePath, ep.TargetFileName, settings))
                    AddInfo(plan, pair);
            }
        }

        if (!string.IsNullOrWhiteSpace(newSeasonFolderName))
        {
            var parent = Directory.GetParent(seasonFolderPath)?.FullName;
            if (parent is not null)
            {
                var normalized = PathSanitizer.SanitizeFileName(newSeasonFolderName.Trim());
                var newSeasonPath = Path.Combine(parent, normalized);
                if (RenamePathOperations.NeedsRename(seasonFolderPath, newSeasonPath))
                {
                    if (Directory.Exists(newSeasonPath))
                        AddConflict(plan, seasonFolderPath, newSeasonPath, $"Season folder already exists: {normalized}");
                    else
                        AddInfo(plan, new RenamePair(seasonFolderPath, newSeasonPath));
                }
            }
        }

        return plan;
    }

    public RenameResult ExecutePlan(RenamePlan plan)
    {
        var batch = plan.ToBatch();
        if (batch.Pairs.Count == 0)
        {
            if (plan.HasConflicts)
                return Fail(FormatConflictMessages(plan));

            return new RenameResult { Success = true, Batch = batch };
        }

        try
        {
            ExecutePairs(batch.Pairs);
            var skipped = FormatConflictMessages(plan);
            return new RenameResult
            {
                Success = true,
                Batch = batch,
                ErrorMessage = string.IsNullOrWhiteSpace(skipped) ? null : skipped
            };
        }
        catch (Exception ex)
        {
            return Fail(ex.Message);
        }
    }

    private static List<RenamePair> RenameFilesInFolder(
        string folder,
        string videoPath,
        string newBaseName,
        AppSettings settings)
    {
        var pairs = new List<RenamePair>();
        var oldVideoStem = Path.GetFileNameWithoutExtension(videoPath);

        foreach (var file in Directory.GetFiles(folder))
        {
            var fileName = Path.GetFileName(file);
            var ext = Path.GetExtension(file);

            if (MediaItemDetector.IsVideoFile(file, settings))
            {
                string newName;
                if (RenamePathOperations.PathsEqualIgnoreCase(file, videoPath))
                    newName = newBaseName + ext;
                else if (MediaItemDetector.IsSupplementaryVideoFile(file))
                    newName = MediaItemDetector.BuildSupplementaryVideoName(file, newBaseName);
                else
                    continue;

                var newPath = Path.Combine(folder, newName);
                if (RenamePathOperations.NeedsRename(file, newPath))
                    pairs.Add(new RenamePair(file, newPath));
            }
            else if (MediaItemDetector.IsSidecarFile(file, settings)
                     && Path.GetFileNameWithoutExtension(file).StartsWith(oldVideoStem, StringComparison.OrdinalIgnoreCase))
            {
                var suffix = fileName[oldVideoStem.Length..];
                var newName = newBaseName + suffix;
                var newPath = Path.Combine(folder, newName);
                if (RenamePathOperations.NeedsRename(file, newPath))
                    pairs.Add(new RenamePair(file, newPath));
            }
        }

        return pairs;
    }

    private static List<RenamePair> RenameEpisodeFiles(
        string sourceVideoPath,
        string targetFileName,
        AppSettings settings,
        string? targetFolder = null)
    {
        var pairs = new List<RenamePair>();
        var folder = Path.GetDirectoryName(sourceVideoPath)!;
        var destFolder = targetFolder ?? folder;
        var oldStem = Path.GetFileNameWithoutExtension(sourceVideoPath);
        var newStem = Path.GetFileNameWithoutExtension(targetFileName);

        foreach (var file in Directory.GetFiles(folder))
        {
            var fileName = Path.GetFileName(file);
            if (!fileName.StartsWith(oldStem, StringComparison.OrdinalIgnoreCase))
                continue;

            string newName;
            if (MediaItemDetector.IsVideoFile(file, settings))
                newName = targetFileName;
            else if (MediaItemDetector.IsSidecarFile(file, settings))
                newName = newStem + fileName[oldStem.Length..];
            else
                continue;

            var newPath = Path.Combine(destFolder, newName);
            if (RenamePathOperations.NeedsRename(file, newPath))
                pairs.Add(new RenamePair(file, newPath));
        }

        return pairs;
    }

    private static void ExecutePairs(List<RenamePair> pairs)
    {
        foreach (var pair in pairs.Where(p => RenamePathOperations.NeedsRename(p.OldFullPath, p.NewFullPath)))
            RenamePathOperations.Move(pair.OldFullPath, pair.NewFullPath);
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

    private static string FormatConflictMessages(RenamePlan plan) =>
        string.Join(Environment.NewLine,
            plan.Conflicts
                .Concat(plan.Items
                    .Where(i => i.Severity == RenamePlanSeverity.Conflict)
                    .Select(i => i.Message))
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .Distinct(StringComparer.OrdinalIgnoreCase));

    private static RenameResult Fail(string message) =>
        new() { Success = false, ErrorMessage = message };
}

public sealed record SeasonEpisodeRename(string SourcePath, string TargetFileName, bool MoveToOwnSubfolder = false);
