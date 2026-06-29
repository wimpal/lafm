using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.Core.Tests;

public sealed class FolderFileServiceTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;
    private readonly FolderFileService _service = new();

    public FolderFileServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-folder-files-test-" + Guid.NewGuid().ToString("N"));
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
    public void ListFiles_returns_all_top_level_files_grouped_by_extension()
    {
        var season = Path.Combine(_root, "Season 01");
        Directory.CreateDirectory(season);
        File.WriteAllText(Path.Combine(season, "Show.S01E01.mkv"), "video");
        File.WriteAllText(Path.Combine(season, "Show.S01E01.nfo"), "meta");
        File.WriteAllText(Path.Combine(season, "Show.S01E01.jpeg"), "image");
        File.WriteAllText(Path.Combine(season, "thumb.jpg"), "thumb");

        var listing = _service.ListFiles(season);

        Assert.Equal(4, listing.Files.Count);
        Assert.Equal(4, listing.ExtensionGroups.Count);
        Assert.Contains(listing.ExtensionGroups, g => g.Extension == ".nfo" && g.Count == 1);
        Assert.Contains(listing.ExtensionGroups, g => g.Extension == ".jpeg" && g.Count == 1);
        Assert.Contains(listing.ExtensionGroups, g => g.Extension == ".mkv" && g.Count == 1);
    }

    [Fact]
    public void DeleteByExtension_removes_matching_files_only()
    {
        var season = Path.Combine(_root, "Season 02");
        Directory.CreateDirectory(season);
        var video = Path.Combine(season, "Show.S01E02.mkv");
        var nfo1 = Path.Combine(season, "Show.S01E02.nfo");
        var nfo2 = Path.Combine(season, "extra.nfo");
        File.WriteAllText(video, "video");
        File.WriteAllText(nfo1, "meta");
        File.WriteAllText(nfo2, "meta");

        var plan = _service.PlanDeleteByExtension(season, ".nfo", _settings);
        Assert.True(plan.IsValid, plan.ErrorMessage);
        Assert.Equal(2, plan.FilePaths.Count);

        var result = _service.ExecuteDelete(plan);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(2, result.DeletedCount);
        Assert.False(File.Exists(nfo1));
        Assert.False(File.Exists(nfo2));
        Assert.True(File.Exists(video));
    }

    [Fact]
    public void DeleteByExtension_rejects_library_root()
    {
        var plan = _service.PlanDeleteByExtension(_root, ".nfo", _settings);
        Assert.False(plan.IsValid);
    }
}
