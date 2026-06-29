using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.Core.Tests;

public sealed class FolderOperationServiceTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;
    private readonly FolderOperationService _service = new();

    public FolderOperationServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-folder-op-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);

        _settings = new AppSettings
        {
            PcMoviesPath = _root
        };
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void Create_folder_on_disk()
    {
        var plan = _service.PlanCreate(_root, "New Folder", _settings);
        Assert.True(plan.IsValid, plan.ErrorMessage);

        var result = _service.ExecuteCreate(plan);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(Directory.Exists(result.NewPath));
    }

    [Fact]
    public void Create_rejects_existing_folder()
    {
        var existing = Path.Combine(_root, "Duplicate");
        Directory.CreateDirectory(existing);

        var plan = _service.PlanCreate(_root, "Duplicate", _settings);
        Assert.False(plan.IsValid);
    }

    [Fact]
    public void Rename_folder()
    {
        var folder = Path.Combine(_root, "Old Name");
        Directory.CreateDirectory(folder);

        var plan = _service.PlanRename(folder, "New Name", _settings);
        Assert.True(plan.IsValid, plan.ErrorMessage);

        var result = _service.ExecuteRename(plan);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(Directory.Exists(result.NewPath));
        Assert.False(Directory.Exists(folder));
        Assert.NotNull(result.Batch);
    }

    [Fact]
    public void Move_folder_to_new_parent()
    {
        var source = Path.Combine(_root, "Film");
        var destParent = Path.Combine(_root, "Collection");
        Directory.CreateDirectory(source);
        Directory.CreateDirectory(destParent);
        File.WriteAllText(Path.Combine(source, "movie.mkv"), "data");

        var plan = _service.PlanMove(source, destParent, _settings);
        Assert.True(plan.IsValid, plan.ErrorMessage);

        var result = _service.ExecuteMove(plan);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(Directory.Exists(Path.Combine(destParent, "Film")));
        Assert.True(File.Exists(Path.Combine(destParent, "Film", "movie.mkv")));
        Assert.False(Directory.Exists(source));
    }

    [Fact]
    public void Delete_rejects_library_root()
    {
        var plan = _service.PlanDelete(_root, _settings);
        Assert.False(plan.IsValid);
    }

    [Fact]
    public void Delete_removes_folder_recursively()
    {
        var folder = Path.Combine(_root, "ToDelete");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "file.txt"), "x");

        var plan = _service.PlanDelete(folder, _settings);
        Assert.True(plan.IsValid, plan.ErrorMessage);
        Assert.True(plan.ItemCount > 0);

        var result = _service.ExecuteDelete(plan);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.False(Directory.Exists(folder));
    }
}
