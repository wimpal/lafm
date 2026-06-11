using Lafm.Core.Media;
using Lafm.Core.Naming;
using Lafm.Core.Settings;

namespace Lafm.Core.Rename;

public sealed class RenameService
{
    public RenameResult ApplyMovieRename(
        string movieFolderPath,
        string newBaseName,
        AppSettings settings)
    {
        try
        {
            if (!Directory.Exists(movieFolderPath))
                return Fail("Movie folder does not exist.");

            var videoPath = MediaItemDetector.GetPrimaryVideoFile(movieFolderPath, settings);
            if (videoPath is null)
                return Fail("No video file found in folder.");

            var pairs = new List<RenamePair>();
            var parent = Directory.GetParent(movieFolderPath)?.FullName;
            if (parent is null)
                return Fail("Invalid parent path.");

            var newFolderPath = Path.Combine(parent, newBaseName);
            if (string.Equals(movieFolderPath, newFolderPath, StringComparison.OrdinalIgnoreCase)
                && Path.GetFileName(movieFolderPath).Equals(newBaseName, StringComparison.OrdinalIgnoreCase))
            {
                return new RenameResult { Success = true, Batch = new RenameBatch { Pairs = [] } };
            }

            if (Directory.Exists(newFolderPath) && !PathsEqual(movieFolderPath, newFolderPath))
                return Fail($"Target folder already exists: {newBaseName}");

            if (!MediaItemDetector.IsMovieCollectionFolder(movieFolderPath, settings))
            {
                var ext = Path.GetExtension(videoPath);
                var newVideoPath = Path.Combine(movieFolderPath, newBaseName + ext);

                if (File.Exists(newVideoPath) && !PathsEqual(videoPath, newVideoPath))
                    return Fail($"Target file already exists: {newBaseName}{ext}");

                pairs.AddRange(RenameFilesInFolder(movieFolderPath, videoPath, newBaseName, settings));
            }

            if (!PathsEqual(movieFolderPath, newFolderPath))
                pairs.Add(new RenamePair(movieFolderPath, newFolderPath));

            ExecutePairs(pairs);
            return new RenameResult { Success = true, Batch = new RenameBatch { Pairs = pairs } };
        }
        catch (Exception ex)
        {
            return Fail(ex.Message);
        }
    }

    public RenameResult ApplyShowFolderRename(string showFolderPath, string newFolderName)
    {
        try
        {
            if (!Directory.Exists(showFolderPath))
                return Fail("Show folder does not exist.");

            var parent = Directory.GetParent(showFolderPath)?.FullName;
            if (parent is null)
                return Fail("Invalid parent path.");

            var newFolderPath = Path.Combine(parent, newFolderName);
            if (string.Equals(showFolderPath, newFolderPath, StringComparison.OrdinalIgnoreCase)
                && Path.GetFileName(showFolderPath).Equals(newFolderName, StringComparison.OrdinalIgnoreCase))
            {
                return new RenameResult { Success = true, Batch = new RenameBatch { Pairs = [] } };
            }

            if (Directory.Exists(newFolderPath) && !PathsEqual(showFolderPath, newFolderPath))
                return Fail($"Target folder already exists: {newFolderName}");

            var pairs = new List<RenamePair> { new(showFolderPath, newFolderPath) };
            ExecutePairs(pairs);
            return new RenameResult { Success = true, Batch = new RenameBatch { Pairs = pairs } };
        }
        catch (Exception ex)
        {
            return Fail(ex.Message);
        }
    }

    public RenameResult ApplySeasonRename(
        string seasonFolderPath,
        string? newSeasonFolderName,
        IReadOnlyList<SeasonEpisodeRename> episodes,
        AppSettings settings)
    {
        try
        {
            if (!Directory.Exists(seasonFolderPath))
                return Fail("Season folder does not exist.");

            var pairs = new List<RenamePair>();
            var currentFolder = seasonFolderPath;

            foreach (var ep in episodes)
            {
                if (!File.Exists(ep.SourcePath))
                    return Fail($"Episode not found: {ep.SourcePath}");

                var dir = Path.GetDirectoryName(ep.SourcePath)!;
                var newPath = Path.Combine(dir, ep.TargetFileName);

                if (File.Exists(newPath) && !PathsEqual(ep.SourcePath, newPath))
                    return Fail($"Target already exists: {ep.TargetFileName}");

                pairs.AddRange(RenameEpisodeFiles(ep.SourcePath, ep.TargetFileName, settings));
            }

            ExecutePairs(pairs);

            if (!string.IsNullOrWhiteSpace(newSeasonFolderName))
            {
                var parent = Directory.GetParent(currentFolder)?.FullName;
                if (parent is not null)
                {
                    var normalized = PathSanitizer.SanitizeFileName(newSeasonFolderName.Trim());
                    var newSeasonPath = Path.Combine(parent, normalized);
                    if (!PathsEqual(currentFolder, newSeasonPath))
                    {
                        if (Directory.Exists(newSeasonPath))
                            return Fail($"Season folder already exists: {normalized}");

                        Directory.Move(currentFolder, newSeasonPath);
                        pairs.Add(new RenamePair(currentFolder, newSeasonPath));
                    }
                }
            }

            return new RenameResult { Success = true, Batch = new RenameBatch { Pairs = pairs } };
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
                var newName = newBaseName + ext;
                var newPath = Path.Combine(folder, newName);
                if (!PathsEqual(file, newPath))
                    pairs.Add(new RenamePair(file, newPath));
            }
            else if (MediaItemDetector.IsSidecarFile(file, settings)
                     && Path.GetFileNameWithoutExtension(file).StartsWith(oldVideoStem, StringComparison.OrdinalIgnoreCase))
            {
                var suffix = fileName[oldVideoStem.Length..];
                var newName = newBaseName + suffix;
                var newPath = Path.Combine(folder, newName);
                if (!PathsEqual(file, newPath))
                    pairs.Add(new RenamePair(file, newPath));
            }
        }

        return pairs;
    }

    private static List<RenamePair> RenameEpisodeFiles(
        string sourceVideoPath,
        string targetFileName,
        AppSettings settings)
    {
        var pairs = new List<RenamePair>();
        var folder = Path.GetDirectoryName(sourceVideoPath)!;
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

            var newPath = Path.Combine(folder, newName);
            if (!PathsEqual(file, newPath))
                pairs.Add(new RenamePair(file, newPath));
        }

        return pairs;
    }

    private static void ExecutePairs(List<RenamePair> pairs)
    {
        foreach (var pair in pairs.Where(p => !PathsEqual(p.OldFullPath, p.NewFullPath)))
        {
            if (File.Exists(pair.OldFullPath))
                File.Move(pair.OldFullPath, pair.NewFullPath);
            else if (Directory.Exists(pair.OldFullPath))
                Directory.Move(pair.OldFullPath, pair.NewFullPath);
        }
    }

    private static bool PathsEqual(string a, string b) =>
        string.Equals(
            Path.GetFullPath(a),
            Path.GetFullPath(b),
            StringComparison.OrdinalIgnoreCase);

    private static RenameResult Fail(string message) =>
        new() { Success = false, ErrorMessage = message };
}

public sealed record SeasonEpisodeRename(string SourcePath, string TargetFileName);
