using Lafm.Core.Naming;
using Lafm.Core.Rename;
using Lafm.Core.Settings;

namespace Lafm.Core.Media;

public sealed class FolderOperationService
{
    public FolderOperationPlan PlanCreate(string parentPath, string name, AppSettings settings)
    {
        if (!Directory.Exists(parentPath))
            return Invalid("Parent folder does not exist.");

        if (!MediaPathGuard.IsUnderMediaRoot(parentPath, settings))
            return Invalid("Parent folder is outside the media library.");

        if (!EnsureWritable(parentPath, settings, out var writeError))
            return Invalid(writeError!);

        var folderName = PathSanitizer.SanitizeFileName(name);
        var targetPath = Path.Combine(parentPath, folderName);

        if (Directory.Exists(targetPath) || File.Exists(targetPath))
            return Invalid($"A file or folder named \"{folderName}\" already exists.");

        return new FolderOperationPlan
        {
            IsValid = true,
            ParentPath = MediaPathGuard.Normalize(parentPath),
            TargetPath = MediaPathGuard.Normalize(targetPath),
            FolderName = folderName
        };
    }

    public FolderOperationPlan PlanRename(string folderPath, string newName, AppSettings settings)
    {
        if (!Directory.Exists(folderPath))
            return Invalid("Folder does not exist.");

        if (MediaPathGuard.IsConfiguredRoot(folderPath, settings))
            return Invalid("Cannot rename a library root folder.");

        var parent = Directory.GetParent(folderPath)?.FullName;
        if (parent is null)
            return Invalid("Folder has no parent.");

        if (!EnsureWritable(parent, settings, out var writeError))
            return Invalid(writeError!);

        var folderName = PathSanitizer.SanitizeFileName(newName);
        var targetPath = Path.Combine(parent, folderName);

        if (RenamePathOperations.PathsEqualIgnoreCase(folderPath, targetPath))
        {
            return new FolderOperationPlan
            {
                IsValid = true,
                SourcePath = MediaPathGuard.Normalize(folderPath),
                TargetPath = MediaPathGuard.Normalize(targetPath),
                FolderName = folderName
            };
        }

        if (Directory.Exists(targetPath) || File.Exists(targetPath))
            return Invalid($"A file or folder named \"{folderName}\" already exists.");

        return new FolderOperationPlan
        {
            IsValid = true,
            SourcePath = MediaPathGuard.Normalize(folderPath),
            TargetPath = MediaPathGuard.Normalize(targetPath),
            FolderName = folderName
        };
    }

    public FolderOperationPlan PlanMove(string sourcePath, string destParentPath, AppSettings settings)
    {
        if (!MediaPathGuard.IsValidMove(sourcePath, destParentPath, settings, out var error))
            return Invalid(error!);

        if (!EnsureWritable(destParentPath, settings, out var writeError))
            return Invalid(writeError!);

        var folderName = Path.GetFileName(sourcePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var targetPath = Path.Combine(destParentPath, folderName);

        if (RenamePathOperations.PathsEqualIgnoreCase(sourcePath, targetPath))
        {
            return new FolderOperationPlan
            {
                IsValid = true,
                SourcePath = MediaPathGuard.Normalize(sourcePath),
                ParentPath = MediaPathGuard.Normalize(destParentPath),
                TargetPath = MediaPathGuard.Normalize(targetPath),
                FolderName = folderName
            };
        }

        if (Directory.Exists(targetPath) || File.Exists(targetPath))
            return Invalid($"A folder named \"{folderName}\" already exists in the destination.");

        return new FolderOperationPlan
        {
            IsValid = true,
            SourcePath = MediaPathGuard.Normalize(sourcePath),
            ParentPath = MediaPathGuard.Normalize(destParentPath),
            TargetPath = MediaPathGuard.Normalize(targetPath),
            FolderName = folderName
        };
    }

    public FolderOperationPlan PlanDelete(string folderPath, AppSettings settings)
    {
        if (!Directory.Exists(folderPath))
            return Invalid("Folder does not exist.");

        if (MediaPathGuard.IsConfiguredRoot(folderPath, settings))
            return Invalid("Cannot delete a library root folder.");

        var parent = Directory.GetParent(folderPath)?.FullName;
        if (parent is null)
            return Invalid("Folder has no parent.");

        if (!EnsureWritable(parent, settings, out var writeError))
            return Invalid(writeError!);

        var itemCount = CountItems(folderPath);
        return new FolderOperationPlan
        {
            IsValid = true,
            SourcePath = MediaPathGuard.Normalize(folderPath),
            ItemCount = itemCount,
            WarningMessage = itemCount > 0
                ? $"This folder contains {itemCount} item(s) and will be permanently deleted. This cannot be undone."
                : null
        };
    }

    public FolderOperationResult ExecuteCreate(FolderOperationPlan plan)
    {
        if (!plan.IsValid || plan.TargetPath is null)
            return Failed(plan.ErrorMessage ?? "Invalid plan.");

        try
        {
            Directory.CreateDirectory(plan.TargetPath);
            return new FolderOperationResult
            {
                Success = true,
                NewPath = plan.TargetPath
            };
        }
        catch (Exception ex)
        {
            return Failed(ex.Message);
        }
    }

    public FolderOperationResult ExecuteRename(FolderOperationPlan plan)
    {
        if (!plan.IsValid || plan.SourcePath is null || plan.TargetPath is null)
            return Failed(plan.ErrorMessage ?? "Invalid plan.");

        if (!RenamePathOperations.NeedsRename(plan.SourcePath, plan.TargetPath))
        {
            return new FolderOperationResult
            {
                Success = true,
                OldPath = plan.SourcePath,
                NewPath = plan.TargetPath
            };
        }

        try
        {
            RenamePathOperations.Move(plan.SourcePath, plan.TargetPath);
            return new FolderOperationResult
            {
                Success = true,
                OldPath = plan.SourcePath,
                NewPath = plan.TargetPath,
                Batch = new RenameBatch
                {
                    Pairs = [new RenamePair(plan.SourcePath, plan.TargetPath)]
                }
            };
        }
        catch (Exception ex)
        {
            return Failed(ex.Message);
        }
    }

    public FolderOperationResult ExecuteMove(FolderOperationPlan plan)
    {
        if (!plan.IsValid || plan.SourcePath is null || plan.TargetPath is null)
            return Failed(plan.ErrorMessage ?? "Invalid plan.");

        if (!RenamePathOperations.NeedsRename(plan.SourcePath, plan.TargetPath))
        {
            return new FolderOperationResult
            {
                Success = true,
                OldPath = plan.SourcePath,
                NewPath = plan.TargetPath
            };
        }

        try
        {
            RenamePathOperations.Move(plan.SourcePath, plan.TargetPath);
            return new FolderOperationResult
            {
                Success = true,
                OldPath = plan.SourcePath,
                NewPath = plan.TargetPath,
                Batch = new RenameBatch
                {
                    Pairs = [new RenamePair(plan.SourcePath, plan.TargetPath)]
                }
            };
        }
        catch (Exception ex)
        {
            return Failed(ex.Message);
        }
    }

    public FolderOperationResult ExecuteDelete(FolderOperationPlan plan)
    {
        if (!plan.IsValid || plan.SourcePath is null)
            return Failed(plan.ErrorMessage ?? "Invalid plan.");

        try
        {
            Directory.Delete(plan.SourcePath, recursive: true);
            return new FolderOperationResult
            {
                Success = true,
                OldPath = plan.SourcePath
            };
        }
        catch (Exception ex)
        {
            return Failed(ex.Message);
        }
    }

    private static bool EnsureWritable(string path, AppSettings settings, out string? error)
    {
        if (MediaPathGuard.IsNasPath(path, settings) && !MediaPathGuard.IsWritableDirectory(path))
        {
            error = "NAS folder is not writable.";
            return false;
        }

        if (!MediaPathGuard.IsWritableDirectory(path))
        {
            error = "Folder is not writable.";
            return false;
        }

        error = null;
        return true;
    }

    private static int CountItems(string folderPath)
    {
        try
        {
            return Directory.EnumerateFileSystemEntries(folderPath).Count();
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private static FolderOperationPlan Invalid(string message) =>
        new() { IsValid = false, ErrorMessage = message };

    private static FolderOperationResult Failed(string message) =>
        new() { Success = false, ErrorMessage = message };
}
