using Lafm.Core.Settings;

namespace Lafm.Core.Media;

public sealed record FolderFileEntry(string FullPath, string FileName, string Extension, long SizeBytes);

public sealed record FolderFileListing(IReadOnlyList<FolderFileEntry> Files, IReadOnlyList<FolderFileExtensionGroup> ExtensionGroups);

public sealed record FolderFileExtensionGroup(string Extension, int Count);

public sealed class FileDeletePlan
{
    public bool IsValid { get; init; }
    public string? ErrorMessage { get; init; }
    public string? WarningMessage { get; init; }
    public string FolderPath { get; init; } = string.Empty;
    public string Extension { get; init; } = string.Empty;
    public IReadOnlyList<string> FilePaths { get; init; } = [];
}

public sealed class FileDeleteResult
{
    public bool Success { get; init; }
    public string? ErrorMessage { get; init; }
    public int DeletedCount { get; init; }
    public IReadOnlyList<string> FailedPaths { get; init; } = [];
}

public sealed class FolderFileService
{
    public FolderFileListing ListFiles(string folderPath)
    {
        if (!Directory.Exists(folderPath))
            return new FolderFileListing([], []);

        var files = new List<FolderFileEntry>();
        try
        {
            foreach (var path in Directory.EnumerateFiles(folderPath).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var info = new FileInfo(path);
                var extension = info.Extension;
                if (string.IsNullOrEmpty(extension))
                    extension = "(no extension)";

                files.Add(new FolderFileEntry(
                    MediaPathGuard.Normalize(path),
                    info.Name,
                    extension,
                    info.Length));
            }
        }
        catch (IOException)
        {
            return new FolderFileListing([], []);
        }
        catch (UnauthorizedAccessException)
        {
            return new FolderFileListing([], []);
        }

        var groups = files
            .GroupBy(f => f.Extension, StringComparer.OrdinalIgnoreCase)
            .Select(g => new FolderFileExtensionGroup(g.Key, g.Count()))
            .OrderBy(g => g.Extension, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new FolderFileListing(files, groups);
    }

    public bool CanDeleteFiles(string folderPath, AppSettings settings) =>
        Directory.Exists(folderPath)
        && MediaPathGuard.IsUnderMediaRoot(folderPath, settings)
        && !MediaPathGuard.IsConfiguredRoot(folderPath, settings)
        && MediaPathGuard.IsWritableDirectory(folderPath);

    public FileDeletePlan PlanDeleteByExtension(string folderPath, string extension, AppSettings settings)
    {
        if (!Directory.Exists(folderPath))
            return Invalid("Folder does not exist.");

        if (!MediaPathGuard.IsUnderMediaRoot(folderPath, settings))
            return Invalid("Folder is outside the media library.");

        if (MediaPathGuard.IsConfiguredRoot(folderPath, settings))
            return Invalid("Cannot delete files from a library root folder.");

        if (!MediaPathGuard.IsWritableDirectory(folderPath))
        {
            var message = MediaPathGuard.IsNasPath(folderPath, settings)
                ? "NAS folder is not writable."
                : "Folder is not writable.";
            return Invalid(message);
        }

        if (string.IsNullOrWhiteSpace(extension))
            return Invalid("No file type selected.");

        var normalizedExtension = NormalizeExtension(extension);
        var listing = ListFiles(folderPath);
        var matches = listing.Files
            .Where(f => ExtensionMatches(f.Extension, normalizedExtension))
            .Select(f => f.FullPath)
            .ToList();

        if (matches.Count == 0)
            return Invalid($"No {normalizedExtension} files found in this folder.");

        return new FileDeletePlan
        {
            IsValid = true,
            FolderPath = MediaPathGuard.Normalize(folderPath),
            Extension = normalizedExtension,
            FilePaths = matches,
            WarningMessage = $"Delete {matches.Count} {normalizedExtension} file(s)? This cannot be undone."
        };
    }

    public FileDeleteResult ExecuteDelete(FileDeletePlan plan)
    {
        if (!plan.IsValid)
            return new FileDeleteResult { Success = false, ErrorMessage = plan.ErrorMessage ?? "Invalid plan." };

        var failed = new List<string>();
        var deleted = 0;

        foreach (var path in plan.FilePaths)
        {
            try
            {
                if (!File.Exists(path))
                    continue;

                File.Delete(path);
                deleted++;
            }
            catch (Exception)
            {
                failed.Add(path);
            }
        }

        if (failed.Count > 0 && deleted == 0)
        {
            return new FileDeleteResult
            {
                Success = false,
                ErrorMessage = "Could not delete the selected files.",
                FailedPaths = failed
            };
        }

        return new FileDeleteResult
        {
            Success = true,
            DeletedCount = deleted,
            FailedPaths = failed,
            ErrorMessage = failed.Count > 0
                ? $"Deleted {deleted} file(s), but {failed.Count} could not be deleted."
                : null
        };
    }

    private static string NormalizeExtension(string extension)
    {
        var trimmed = extension.Trim();
        if (trimmed.Equals("(no extension)", StringComparison.OrdinalIgnoreCase))
            return "(no extension)";

        return trimmed.StartsWith('.') ? trimmed : "." + trimmed;
    }

    private static bool ExtensionMatches(string fileExtension, string targetExtension)
    {
        if (targetExtension.Equals("(no extension)", StringComparison.OrdinalIgnoreCase))
            return fileExtension.Equals("(no extension)", StringComparison.OrdinalIgnoreCase);

        return string.Equals(fileExtension, targetExtension, StringComparison.OrdinalIgnoreCase);
    }

    private static FileDeletePlan Invalid(string message) =>
        new() { IsValid = false, ErrorMessage = message };
}
