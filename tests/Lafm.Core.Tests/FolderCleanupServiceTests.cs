using Lafm.Core.Media;
using Lafm.Core.Rename;
using Lafm.Core.Settings;

namespace Lafm.Core.Tests;

public sealed class FolderCleanupServiceTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;
    private readonly FolderCleanupService _service = new();

    public FolderCleanupServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-folder-cleanup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _settings = new AppSettings
        {
            PcMoviesPath = _root,
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".srt", ".nfo"]
        };
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Theory]
    [InlineData("Subtitles - [SRT-MicroDVD]")]
    [InlineData("Subs")]
    [InlineData("subtitles")]
    [InlineData("Captions (EN)")]
    public void IsSubtitleContainerFolderName_accepts_common_subtitle_folder_names(string name)
    {
        Assert.True(SubtitleSidecarLocator.IsSubtitleContainerFolderName(name));
    }

    [Fact]
    public void Nested_dump_flattens_movies_and_subtitles_into_parent_subfolders()
    {
        var parent = Path.Combine(_root, "RoboCop Collection");
        var dump = Path.Combine(parent, "RoboCop 1, 2, 3, 4 - Complete Collection 1987-2014");
        var subs = Path.Combine(parent, "Subtitles - [SRT-MicroDVD]");
        Directory.CreateDirectory(dump);
        Directory.CreateDirectory(subs);

        var movieOne = Path.Combine(dump, "RoboCop.1987.mkv");
        var movieTwo = Path.Combine(dump, "RoboCop.2.1990.mkv");
        File.WriteAllText(movieOne, "movie-1");
        File.WriteAllText(movieTwo, "movie-2");
        File.WriteAllText(Path.Combine(subs, "RoboCop.1987.en.srt"), "subs-1");
        File.WriteAllText(Path.Combine(subs, "RoboCop.2.1990.en.srt"), "subs-2");

        var scope = _service.ResolveScope(parent, _settings);
        Assert.Equal(FolderCleanupLayout.NestedDump, scope.Layout);
        Assert.Equal(parent, scope.CleanupRoot);

        var plan = _service.BuildPlan(scope, _settings);
        Assert.False(plan.HasConflicts, string.Join("; ", plan.Conflicts));

        var result = _service.Execute(plan, scope);
        Assert.True(result.Success, result.ErrorMessage);

        Assert.True(File.Exists(Path.Combine(parent, "Robocop.1987", "RoboCop.1987.mkv")));
        Assert.True(File.Exists(Path.Combine(parent, "Robocop.1987", "RoboCop.1987.en.srt")));
        Assert.True(File.Exists(Path.Combine(parent, "Robocop.2.1990", "RoboCop.2.1990.mkv")));
        Assert.True(File.Exists(Path.Combine(parent, "Robocop.2.1990", "RoboCop.2.1990.en.srt")));
        Assert.False(Directory.Exists(dump));
        Assert.False(Directory.Exists(subs));
    }

    [Fact]
    public void Selecting_nested_dump_resolves_cleanup_root_to_parent()
    {
        var parent = Path.Combine(_root, "Collection");
        var dump = Path.Combine(parent, "Movies Dump");
        var subs = Path.Combine(parent, "Subtitles - [SRT-MicroDVD]");
        Directory.CreateDirectory(dump);
        Directory.CreateDirectory(subs);
        File.WriteAllText(Path.Combine(dump, "Movie.A.mkv"), "a");
        File.WriteAllText(Path.Combine(dump, "Movie.B.mkv"), "b");
        File.WriteAllText(Path.Combine(subs, "Movie.A.en.srt"), "subs");

        var scope = _service.ResolveScope(dump, _settings);

        Assert.Equal(parent, scope.CleanupRoot);
        Assert.Equal(FolderCleanupLayout.NestedDump, scope.Layout);
    }

    [Fact]
    public void Flat_collection_wraps_movies_and_relocates_misplaced_subtitles()
    {
        var folder = Path.Combine(_root, "Wes Anderson Collection");
        var subs = Path.Combine(folder, "subs");
        Directory.CreateDirectory(subs);
        var movieOne = Path.Combine(folder, "Bottle.Rocket.1996.mkv");
        var movieTwo = Path.Combine(folder, "Rushmore.1998.mkv");
        File.WriteAllText(movieOne, "movie-1");
        File.WriteAllText(movieTwo, "movie-2");
        File.WriteAllText(Path.Combine(subs, "Bottle.Rocket.1996.en.srt"), "subs-1");

        var scope = _service.ResolveScope(folder, _settings);
        Assert.Equal(FolderCleanupLayout.FlatCollection, scope.Layout);

        var plan = _service.BuildPlan(scope, _settings);
        var result = _service.Execute(plan, scope);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(File.Exists(Path.Combine(folder, "Bottle.Rocket.1996", "Bottle.Rocket.1996.mkv")));
        Assert.True(File.Exists(Path.Combine(folder, "Bottle.Rocket.1996", "Bottle.Rocket.1996.en.srt")));
        Assert.True(File.Exists(Path.Combine(folder, "Rushmore.1998", "Rushmore.1998.mkv")));
        Assert.False(Directory.Exists(subs));
    }

    [Fact]
    public void Single_movie_relocates_misplaced_subtitles_without_wrapping()
    {
        var folder = Path.Combine(_root, "Movie (2020)");
        var subs = Path.Combine(folder, "subs");
        Directory.CreateDirectory(subs);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        File.WriteAllText(video, "movie");
        File.WriteAllText(Path.Combine(subs, "Movie (2020).en.srt"), "subs");

        var scope = _service.ResolveScope(folder, _settings);
        Assert.Equal(FolderCleanupLayout.SingleMovie, scope.Layout);

        var plan = _service.BuildPlan(scope, _settings);
        var result = _service.Execute(plan, scope);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(File.Exists(Path.Combine(folder, "Movie (2020).mkv")));
        Assert.True(File.Exists(Path.Combine(folder, "Movie (2020).en.srt")));
        Assert.False(File.Exists(Path.Combine(subs, "Movie (2020).en.srt")));
        Assert.False(Directory.Exists(subs));
    }

    [Fact]
    public void BuildPlan_warns_when_container_subtitles_cannot_be_matched()
    {
        var parent = Path.Combine(_root, "Collection");
        var dump = Path.Combine(parent, "Movies Dump");
        var subs = Path.Combine(parent, "Subtitles - [SRT-MicroDVD]");
        Directory.CreateDirectory(dump);
        Directory.CreateDirectory(subs);
        File.WriteAllText(Path.Combine(dump, "Movie.A.mkv"), "a");
        File.WriteAllText(Path.Combine(dump, "Movie.B.mkv"), "b");
        File.WriteAllText(Path.Combine(subs, "unrelated.en.srt"), "subs");

        var plan = _service.BuildPlan(parent, _settings);

        Assert.Contains(plan.Warnings, w => w.Contains("could not be matched", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void BuildPlan_conflicts_when_target_movie_folder_already_exists()
    {
        var folder = Path.Combine(_root, "Collection");
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(Path.Combine(folder, "Movie.A"));
        File.WriteAllText(Path.Combine(folder, "Movie.A.mkv"), "a");
        File.WriteAllText(Path.Combine(folder, "Movie.B.mkv"), "b");

        var plan = _service.BuildPlan(folder, _settings);

        Assert.True(plan.HasConflicts);
        Assert.Contains(plan.Conflicts, c => c.Contains("Target folder already exists", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Single_movie_keeps_subtitle_folder_when_other_files_remain()
    {
        var folder = Path.Combine(_root, "Movie (2020)");
        var subs = Path.Combine(folder, "subs");
        Directory.CreateDirectory(subs);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        File.WriteAllText(video, "movie");
        File.WriteAllText(Path.Combine(subs, "Movie (2020).en.srt"), "subs");
        File.WriteAllText(Path.Combine(subs, "readme.txt"), "notes");

        var scope = _service.ResolveScope(folder, _settings);
        var plan = _service.BuildPlan(scope, _settings);
        var result = _service.Execute(plan, scope);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(File.Exists(Path.Combine(folder, "Movie (2020).en.srt")));
        Assert.True(Directory.Exists(subs));
        Assert.True(File.Exists(Path.Combine(subs, "readme.txt")));
    }

    [Fact]
    public void TryDeleteEmptyDirectoryTree_removes_empty_shell_but_not_cleanup_root()
    {
        var parent = Path.Combine(_root, "Parent");
        var shell = Path.Combine(parent, "Empty Shell");
        Directory.CreateDirectory(shell);

        FolderCleanupService.TryDeleteEmptyDirectoryTree(shell, parent);

        Assert.False(Directory.Exists(shell));
        Assert.True(Directory.Exists(parent));
    }

    [Fact]
    public void TryDeleteEmptyDirectoryTree_prunes_nested_empty_children()
    {
        var parent = Path.Combine(_root, "Parent");
        var shell = Path.Combine(parent, "subs");
        var nested = Path.Combine(shell, "Show.S01E01");
        Directory.CreateDirectory(nested);

        FolderCleanupService.TryDeleteEmptyDirectoryTree(shell, parent);

        Assert.False(Directory.Exists(nested));
        Assert.False(Directory.Exists(shell));
        Assert.True(Directory.Exists(parent));
    }
}
