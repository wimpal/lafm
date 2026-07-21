using Lafm.Core.Rename;
using Lafm.Core.Settings;

namespace Lafm.Core.Tests;

public sealed class RenameServiceTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;
    private readonly RenameService _service = new();

    public RenameServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-rename-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);

        _settings = new AppSettings
        {
            PcMoviesPath = _root,
            VideoExtensions = [".mkv", ".mp4"],
            SidecarExtensions = [".srt", ".nfo"]
        };
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void Single_movie_folder_renames_folder_and_movie_file()
    {
        var folder = Path.Combine(_root, "Old Name");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Old.Name.2020.mkv"), "movie");

        var plan = _service.PlanMovieRename(folder, "New Name (2020)", _settings);
        var result = _service.ExecutePlan(plan);

        Assert.False(plan.HasConflicts);
        Assert.True(result.Success, result.ErrorMessage);
        var newFolder = Path.Combine(_root, "New Name (2020)");
        Assert.True(Directory.Exists(newFolder));
        Assert.True(File.Exists(Path.Combine(newFolder, "New Name (2020).mkv")));
    }

    [Fact]
    public void Collection_folder_renames_only_folder_and_keeps_movie_files()
    {
        var folder = Path.Combine(_root, "Old Collection");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Movie.One.2001.mkv"), "movie-1");
        File.WriteAllText(Path.Combine(folder, "Movie.Two.2002.mp4"), "movie-2");

        var plan = _service.PlanMovieRename(folder, "New Collection", _settings);
        var result = _service.ExecutePlan(plan);

        Assert.True(result.Success, result.ErrorMessage);
        var newFolder = Path.Combine(_root, "New Collection");
        Assert.True(Directory.Exists(newFolder));
        Assert.True(File.Exists(Path.Combine(newFolder, "Movie.One.2001.mkv")));
        Assert.True(File.Exists(Path.Combine(newFolder, "Movie.Two.2002.mp4")));
        Assert.False(File.Exists(Path.Combine(newFolder, "New Collection.mkv")));
        Assert.False(File.Exists(Path.Combine(newFolder, "New Collection.mp4")));
    }

    [Fact]
    public void Collection_folder_renames_individual_movie_files()
    {
        var folder = Path.Combine(_root, "Back To The Future Trilogy");
        Directory.CreateDirectory(folder);
        var movieOne = Path.Combine(folder, "Back To The Future 1985 Remastered 1080p.mkv");
        var movieTwo = Path.Combine(folder, "Back To The Future Part II 1989 Remastered 1080p.mkv");
        File.WriteAllText(movieOne, "movie-1");
        File.WriteAllText(movieTwo, "movie-2");

        var plan = _service.PlanMovieCollectionRename(folder, null,
        [
            new SeasonEpisodeRename(movieOne, "Back To The Future (1985).mkv"),
            new SeasonEpisodeRename(movieTwo, "Back To The Future Part II (1989).mkv")
        ], _settings);

        Assert.False(plan.HasConflicts);
        Assert.Equal(2, plan.Items.Count);

        var result = _service.ExecutePlan(plan);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(Directory.Exists(folder));
        Assert.True(File.Exists(Path.Combine(folder, "Back To The Future (1985).mkv")));
        Assert.True(File.Exists(Path.Combine(folder, "Back To The Future Part II (1989).mkv")));
        Assert.False(File.Exists(movieOne));
        Assert.False(File.Exists(movieTwo));
    }

    [Fact]
    public void Collection_rename_includes_folder_when_requested()
    {
        var folder = Path.Combine(_root, "Old Trilogy Name");
        Directory.CreateDirectory(folder);
        var movieOne = Path.Combine(folder, "Movie.One.2001.mkv");
        File.WriteAllText(movieOne, "movie-1");

        var plan = _service.PlanMovieCollectionRename(folder, "Back To The Future Trilogy",
        [
            new SeasonEpisodeRename(movieOne, "Movie One (2001).mkv")
        ], _settings);

        Assert.False(plan.HasConflicts);
        Assert.Equal(2, plan.Items.Count);
        Assert.Contains(plan.Items, i => i.OldFullPath == folder);

        var result = _service.ExecutePlan(plan);

        Assert.True(result.Success, result.ErrorMessage);
        var newFolder = Path.Combine(_root, "Back To The Future Trilogy");
        Assert.True(Directory.Exists(newFolder));
        Assert.False(Directory.Exists(folder));
        Assert.True(File.Exists(Path.Combine(newFolder, "Movie One (2001).mkv")));
    }

    [Fact]
    public void Movie_with_sample_file_renames_folder_movie_and_sample()
    {
        var folder = Path.Combine(_root, "Kingsman.The.Golden.Circle.2017.1080p");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Kingsman The Golden Circle (2017).mkv"), "movie");
        File.WriteAllText(Path.Combine(folder, "Kingsman The Golden Circle sample (2017).mkv"), "sample");

        var plan = _service.PlanMovieRename(folder, "Kingsman The Golden Circle (2017)", _settings);
        var result = _service.ExecutePlan(plan);

        Assert.True(result.Success, result.ErrorMessage);
        var newFolder = Path.Combine(_root, "Kingsman The Golden Circle (2017)");
        Assert.True(Directory.Exists(newFolder));
        Assert.True(File.Exists(Path.Combine(newFolder, "Kingsman The Golden Circle (2017).mkv")));
        Assert.True(File.Exists(Path.Combine(newFolder, "Kingsman The Golden Circle sample (2017).mkv")));
    }

    [Fact]
    public void Case_only_rename_updates_folder_and_movie_file()
    {
        var folder = Path.Combine(_root, "kingsman the golden circle (2017)");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "kingsman the golden circle (2017).mkv"), "movie");

        var plan = _service.PlanMovieRename(folder, "Kingsman the golden circle (2017)", _settings);
        var result = _service.ExecutePlan(plan);

        Assert.True(result.Success, result.ErrorMessage);
        var newFolder = Path.Combine(_root, "Kingsman the golden circle (2017)");
        Assert.True(Directory.Exists(newFolder));
        Assert.Equal("Kingsman the golden circle (2017).mkv",
            Directory.GetFiles(newFolder).Select(Path.GetFileName).Single());
    }

    [Fact]
    public void Collection_rename_moves_movies_to_own_subfolders_when_requested()
    {
        var folder = Path.Combine(_root, "Wes Anderson Collection");
        Directory.CreateDirectory(folder);
        var movieOne = Path.Combine(folder, "Bottle.Rocket.1996.mkv");
        var movieTwo = Path.Combine(folder, "Rushmore.1998.mkv");
        File.WriteAllText(movieOne, "movie-1");
        File.WriteAllText(Path.Combine(folder, "Bottle.Rocket.1996.en.srt"), "subs-1");
        File.WriteAllText(movieTwo, "movie-2");

        var plan = _service.PlanMovieCollectionRename(folder, null,
        [
            new SeasonEpisodeRename(movieOne, "Bottle Rocket (1996).mkv", MoveToOwnSubfolder: true),
            new SeasonEpisodeRename(movieTwo, "Rushmore (1998).mkv", MoveToOwnSubfolder: true)
        ], _settings);

        Assert.False(plan.HasConflicts);
        var result = _service.ExecutePlan(plan);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(File.Exists(Path.Combine(folder, "Bottle Rocket (1996)", "Bottle Rocket (1996).mkv")));
        Assert.True(File.Exists(Path.Combine(folder, "Bottle Rocket (1996)", "Bottle Rocket (1996).en.srt")));
        Assert.True(File.Exists(Path.Combine(folder, "Rushmore (1998)", "Rushmore (1998).mkv")));
        Assert.False(File.Exists(movieOne));
        Assert.False(File.Exists(movieTwo));
    }

    [Fact]
    public void Show_folder_renames_folder_only()
    {
        var seriesRoot = Path.Combine(_root, "series");
        Directory.CreateDirectory(seriesRoot);
        _settings.PcSeriesPath = seriesRoot;

        var show = Path.Combine(seriesRoot, "Old Show Name");
        var season = Path.Combine(show, "Season 01");
        Directory.CreateDirectory(season);
        File.WriteAllText(Path.Combine(season, "Old Show Name - s01e01.mkv"), "episode");

        var plan = _service.PlanShowFolderRename(show, "New Show Name (2018)");
        var result = _service.ExecutePlan(plan);

        Assert.True(result.Success, result.ErrorMessage);
        var newShow = Path.Combine(seriesRoot, "New Show Name (2018)");
        Assert.True(Directory.Exists(newShow));
        Assert.True(Directory.Exists(Path.Combine(newShow, "Season 01")));
        Assert.False(Directory.Exists(show));
    }

    [Fact]
    public void Loose_movie_wrap_moves_video_and_sidecars_into_new_folder()
    {
        var video = Path.Combine(_root, "Bottle Rocket (1996).mkv");
        File.WriteAllText(video, "movie");
        File.WriteAllText(Path.Combine(_root, "Bottle Rocket (1996).en.srt"), "subs");

        var plan = _service.PlanLooseMovieWrapToFolder(video, _settings);
        var result = _service.ExecutePlan(plan);

        Assert.False(plan.HasConflicts);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(File.Exists(Path.Combine(_root, "Bottle Rocket (1996)", "Bottle Rocket (1996).mkv")));
        Assert.True(File.Exists(Path.Combine(_root, "Bottle Rocket (1996)", "Bottle Rocket (1996).en.srt")));
        Assert.False(File.Exists(video));
    }

    [Fact]
    public void Loose_movie_wrap_batch_moves_each_selected_movie_to_its_own_folder()
    {
        var videoOne = Path.Combine(_root, "Bottle Rocket (1996).mkv");
        var videoTwo = Path.Combine(_root, "Rushmore (1998).mkv");
        File.WriteAllText(videoOne, "movie-1");
        File.WriteAllText(videoTwo, "movie-2");

        var plan = _service.PlanLooseMovieWrapToFolder([videoOne, videoTwo], _settings);
        var result = _service.ExecutePlan(plan);

        Assert.False(plan.HasConflicts);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(File.Exists(Path.Combine(_root, "Bottle Rocket (1996)", "Bottle Rocket (1996).mkv")));
        Assert.True(File.Exists(Path.Combine(_root, "Rushmore (1998)", "Rushmore (1998).mkv")));
        Assert.False(File.Exists(videoOne));
        Assert.False(File.Exists(videoTwo));
    }

    [Fact]
    public void Season_rename_continues_when_some_episodes_already_match_target_name()
    {
        var seriesRoot = Path.Combine(_root, "series");
        _settings.PcSeriesPath = seriesRoot;
        var season = Path.Combine(seriesRoot, "Atlanta (2016)", "Season 1");
        Directory.CreateDirectory(season);

        var ep1 = Path.Combine(season, "Atlanta - s01e01 - The Big Bang.mkv");
        var ep2 = Path.Combine(season, "Atlanta.S01E02.mkv");
        File.WriteAllText(ep1, "ep1");
        File.WriteAllText(ep2, "ep2");

        var plan = _service.PlanSeasonRename(season, null,
        [
            new SeasonEpisodeRename(ep1, "Atlanta - s01e01 - The Big Bang.mkv"),
            new SeasonEpisodeRename(ep2, "Atlanta - s01e02 - Streets on Lock.mkv")
        ], _settings);

        Assert.False(plan.HasConflicts);
        Assert.Single(plan.Items);

        var result = _service.ExecutePlan(plan);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(File.Exists(ep1));
        Assert.True(File.Exists(Path.Combine(season, "Atlanta - s01e02 - Streets on Lock.mkv")));
        Assert.False(File.Exists(ep2));
    }

    [Fact]
    public void Season_rename_skips_conflicts_and_applies_remaining_episodes()
    {
        var seriesRoot = Path.Combine(_root, "series");
        _settings.PcSeriesPath = seriesRoot;
        var season = Path.Combine(seriesRoot, "Atlanta (2016)", "Season 1");
        Directory.CreateDirectory(season);

        var ep1Existing = Path.Combine(season, "Atlanta - s01e01 - The Big Bang.mkv");
        var ep1Old = Path.Combine(season, "Atlanta.S01E01.mkv");
        var ep2Old = Path.Combine(season, "Atlanta.S01E02.mkv");
        var ep3Old = Path.Combine(season, "Atlanta.S01E03.mkv");
        File.WriteAllText(ep1Existing, "ep1-existing");
        File.WriteAllText(ep1Old, "ep1-old");
        File.WriteAllText(ep2Old, "ep2");
        File.WriteAllText(ep3Old, "ep3");

        var plan = _service.PlanSeasonRename(season, null,
        [
            new SeasonEpisodeRename(ep1Old, "Atlanta - s01e01 - The Big Bang.mkv"),
            new SeasonEpisodeRename(ep2Old, "Atlanta - s01e02 - Streets on Lock.mkv"),
            new SeasonEpisodeRename(ep3Old, "Atlanta - s01e03 - Power Trip.mkv")
        ], _settings);

        Assert.True(plan.HasConflicts);
        Assert.True(plan.HasApplicableRenames);
        Assert.Equal(2, plan.ToBatch().Pairs.Count);

        var result = _service.ExecutePlan(plan);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("Target already exists", result.ErrorMessage ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(ep1Existing));
        Assert.True(File.Exists(Path.Combine(season, "Atlanta - s01e02 - Streets on Lock.mkv")));
        Assert.True(File.Exists(Path.Combine(season, "Atlanta - s01e03 - Power Trip.mkv")));
        Assert.True(File.Exists(ep1Old));
    }

    [Fact]
    public void ExecutePlan_fails_when_only_conflicts_exist()
    {
        var seriesRoot = Path.Combine(_root, "series");
        _settings.PcSeriesPath = seriesRoot;
        var season = Path.Combine(seriesRoot, "Atlanta (2016)", "Season 1");
        Directory.CreateDirectory(season);

        var ep1Existing = Path.Combine(season, "Atlanta - s01e01 - The Big Bang.mkv");
        var ep1Old = Path.Combine(season, "Atlanta.S01E01.mkv");
        File.WriteAllText(ep1Existing, "ep1-existing");
        File.WriteAllText(ep1Old, "ep1-old");

        var plan = _service.PlanSeasonRename(season, null,
        [
            new SeasonEpisodeRename(ep1Old, "Atlanta - s01e01 - The Big Bang.mkv")
        ], _settings);

        Assert.True(plan.HasConflicts);
        Assert.False(plan.HasApplicableRenames);

        var result = _service.ExecutePlan(plan);

        Assert.False(result.Success);
        Assert.Contains("Target already exists", result.ErrorMessage ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }
}
