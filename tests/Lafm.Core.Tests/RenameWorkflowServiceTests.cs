using Lafm.Core.Rename;
using Lafm.Core.Settings;

namespace Lafm.Core.Tests;

public sealed class RenameWorkflowServiceTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;
    private readonly RenameWorkflowService _service = new();

    public RenameWorkflowServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-rename-workflow-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _settings = new AppSettings
        {
            PcMoviesPath = _root,
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".srt"]
        };
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void Collection_rename_to_subfolders_includes_misplaced_subtitle_relocate()
    {
        var folder = Path.Combine(_root, "Wes Anderson Collection");
        var subs = Path.Combine(folder, "subs");
        Directory.CreateDirectory(subs);
        var video = Path.Combine(folder, "Bottle.Rocket.1996.mkv");
        File.WriteAllText(video, "movie");
        File.WriteAllText(Path.Combine(subs, "Bottle.Rocket.1996.en.srt"), "subs");

        var plan = _service.PlanMovieCollectionRename(folder, null,
        [
            new SeasonEpisodeRename(video, "Bottle Rocket (1996).mkv", MoveToOwnSubfolder: true)
        ], _settings);

        var result = _service.ExecutePlan(plan);

        Assert.True(result.Success, result.ErrorMessage);
        var movieFolder = Path.Combine(folder, "Bottle Rocket (1996)");
        Assert.True(File.Exists(Path.Combine(movieFolder, "Bottle Rocket (1996).mkv")));
        Assert.True(File.Exists(Path.Combine(movieFolder, "Bottle Rocket (1996).en.srt")));
    }

    [Fact]
    public void Movie_rename_includes_subtitle_relocate_in_same_plan()
    {
        var folder = Path.Combine(_root, "Old Name");
        var subs = Path.Combine(folder, "subs");
        Directory.CreateDirectory(subs);
        var video = Path.Combine(folder, "Old Name.mkv");
        var source = Path.Combine(subs, "Old Name.en.srt");
        File.WriteAllText(video, "movie");
        File.WriteAllText(source, "subs");

        var plan = _service.PlanMovieRename(folder, "New Name (2020)", _settings);
        var result = _service.ExecutePlan(plan);

        Assert.True(result.Success, result.ErrorMessage);
        var newFolder = Path.Combine(_root, "New Name (2020)");
        Assert.True(File.Exists(Path.Combine(newFolder, "New Name (2020).mkv")));
        Assert.True(File.Exists(Path.Combine(newFolder, "New Name (2020).en.srt")));
        Assert.False(File.Exists(source));
    }

    [Fact]
    public void Movie_rename_includes_relocate_items_when_misplaced_subtitles_exist()
    {
        var folder = Path.Combine(_root, "Old Name");
        var subs = Path.Combine(folder, "subs");
        Directory.CreateDirectory(subs);
        var video = Path.Combine(folder, "Old Name.mkv");
        File.WriteAllText(video, "movie");
        File.WriteAllText(Path.Combine(subs, "Old Name.srt"), "subs");

        var plan = _service.PlanMovieRename(folder, "New Name (2020)", _settings);

        Assert.Contains(plan.Items, i => i.OldFullPath.Contains("subs", StringComparison.OrdinalIgnoreCase));
    }
}
