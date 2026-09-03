using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.Core.Tests;

public class MediaItemDetectorTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;

    public MediaItemDetectorTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-media-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);

        _settings = new AppSettings
        {
            PcMoviesPath = Path.Combine(_root, "pc-movies"),
            PcDocumentariesPath = Path.Combine(_root, "pc-docs"),
            PcSeriesPath = Path.Combine(_root, "pc-series"),
            NasMoviesPath = Path.Combine(_root, "nas-movies"),
            NasDocumentariesPath = Path.Combine(_root, "nas-docs"),
            NasShowsPath = Path.Combine(_root, "nas-shows"),
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".nfo"]
        };

        Directory.CreateDirectory(_settings.PcMoviesPath);
        Directory.CreateDirectory(_settings.PcDocumentariesPath);
        Directory.CreateDirectory(_settings.PcSeriesPath);
        Directory.CreateDirectory(_settings.NasMoviesPath);
        Directory.CreateDirectory(_settings.NasDocumentariesPath);
        Directory.CreateDirectory(_settings.NasShowsPath);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void ClassifyPath_nas_movie_folder()
    {
        var movie = Path.Combine(_settings.NasMoviesPath, "Inception (2010)");
        Directory.CreateDirectory(movie);
        File.WriteAllText(Path.Combine(movie, "Inception (2010).mkv"), "x");

        var kind = MediaItemDetector.ClassifyPath(movie, _settings);

        Assert.Equal(MediaSelectionKind.MovieFolder, kind);
    }

    [Fact]
    public void ClassifyPath_documentary_folder_as_movie()
    {
        var documentary = Path.Combine(_settings.PcDocumentariesPath, "Free Solo (2018)");
        Directory.CreateDirectory(documentary);
        File.WriteAllText(Path.Combine(documentary, "Free Solo (2018).mkv"), "x");

        var kind = MediaItemDetector.ClassifyPath(documentary, _settings);

        Assert.Equal(MediaSelectionKind.MovieFolder, kind);
    }

    [Fact]
    public void ClassifyPath_documentary_season_with_episodes_as_season()
    {
        var show = Path.Combine(_settings.PcDocumentariesPath, "Planet Earth");
        var season = Path.Combine(show, "Season 01");
        Directory.CreateDirectory(season);
        File.WriteAllText(Path.Combine(season, "Planet Earth - s01e01.mkv"), "x");

        var kind = MediaItemDetector.ClassifyPath(season, _settings);

        Assert.Equal(MediaSelectionKind.SeasonFolder, kind);
    }

    [Fact]
    public void ClassifyPath_documentary_show_with_seasons_as_show()
    {
        var show = Path.Combine(_settings.PcDocumentariesPath, "Planet Earth");
        var season = Path.Combine(show, "Season 01");
        Directory.CreateDirectory(season);
        File.WriteAllText(Path.Combine(season, "Planet Earth - s01e01.mkv"), "x");

        var kind = MediaItemDetector.ClassifyPath(show, _settings);

        Assert.Equal(MediaSelectionKind.ShowFolder, kind);
    }

    [Fact]
    public void ClassifyPath_documentary_flat_season_with_bare_episode_codes()
    {
        var flatSeason = Path.Combine(_settings.PcDocumentariesPath, "Ken Burns - The Vietnam War");
        Directory.CreateDirectory(flatSeason);
        File.WriteAllText(Path.Combine(flatSeason, "The Vietnam War 2017 E01 Deja Vu.mkv"), "x");
        File.WriteAllText(Path.Combine(flatSeason, "The Vietnam War 2017 E02 Riding the Tiger.mkv"), "x");

        var kind = MediaItemDetector.ClassifyPath(flatSeason, _settings);

        Assert.Equal(MediaSelectionKind.SeasonFolder, kind);
    }

    [Fact]
    public void Documentary_treatment_movie_forces_collection_despite_episode_codes()
    {
        var folder = Path.Combine(_settings.PcDocumentariesPath, "Forced Movie");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Show E01.mkv"), "x");
        File.WriteAllText(Path.Combine(folder, "Show E02.mkv"), "x");

        MediaItemDetector.SetDocumentaryFolderTreatment(folder, DocumentaryFolderTreatment.Movie, _settings);

        Assert.Equal(MediaSelectionKind.MovieFolder, MediaItemDetector.ClassifyPath(folder, _settings));
        Assert.True(MediaItemDetector.IsMovieCollectionFolder(folder, _settings));
    }

    [Fact]
    public void Documentary_treatment_series_forces_season_without_episode_codes()
    {
        var folder = Path.Combine(_settings.PcDocumentariesPath, "Forced Series");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Part One.mkv"), "x");
        File.WriteAllText(Path.Combine(folder, "Part Two.mkv"), "x");

        MediaItemDetector.SetDocumentaryFolderTreatment(folder, DocumentaryFolderTreatment.Series, _settings);

        Assert.Equal(MediaSelectionKind.SeasonFolder, MediaItemDetector.ClassifyPath(folder, _settings));
    }

    [Fact]
    public void ClassifyPath_nas_show_folder()
    {
        var show = Path.Combine(_settings.NasShowsPath, "Breaking Bad");
        Directory.CreateDirectory(show);
        var season = Path.Combine(show, "Season 01");
        Directory.CreateDirectory(season);
        File.WriteAllText(Path.Combine(season, "Breaking Bad - s01e01.mkv"), "x");

        var kind = MediaItemDetector.ClassifyPath(show, _settings);

        Assert.Equal(MediaSelectionKind.ShowFolder, kind);
    }

    [Fact]
    public void ClassifyPath_nas_season_folder()
    {
        var show = Path.Combine(_settings.NasShowsPath, "The Office");
        var season = Path.Combine(show, "The Office - Season 01");
        Directory.CreateDirectory(season);
        File.WriteAllText(Path.Combine(season, "The Office - s01e01.mkv"), "x");

        var kind = MediaItemDetector.ClassifyPath(season, _settings);

        Assert.Equal(MediaSelectionKind.SeasonFolder, kind);
    }

    [Fact]
    public void ClassifyPath_flat_season_folder_without_episode_codes()
    {
        var flatSeason = Path.Combine(_settings.PcSeriesPath, "Some Show - Season 01");
        Directory.CreateDirectory(flatSeason);
        File.WriteAllText(Path.Combine(flatSeason, "Some Show - 01 Pilot.mkv"), "x");
        File.WriteAllText(Path.Combine(flatSeason, "Some Show - 02 Second.mkv"), "x");

        var kind = MediaItemDetector.ClassifyPath(flatSeason, _settings);

        Assert.Equal(MediaSelectionKind.SeasonFolder, kind);
    }

    [Fact]
    public void ClassifyPath_flat_season_folder_with_1x01_episode_codes()
    {
        var flatSeason = Path.Combine(_settings.PcSeriesPath, "Some Show");
        Directory.CreateDirectory(flatSeason);
        File.WriteAllText(Path.Combine(flatSeason, "Some Show - 1x01.mkv"), "x");

        var kind = MediaItemDetector.ClassifyPath(flatSeason, _settings);

        Assert.Equal(MediaSelectionKind.SeasonFolder, kind);
    }

    [Fact]
    public void ClassifyPath_pc_movie_still_works()
    {
        var movie = Path.Combine(_settings.PcMoviesPath, "Alpha (2020)");
        Directory.CreateDirectory(movie);
        File.WriteAllText(Path.Combine(movie, "Alpha (2020).mkv"), "x");

        var kind = MediaItemDetector.ClassifyPath(movie, _settings);

        Assert.Equal(MediaSelectionKind.MovieFolder, kind);
    }

    [Fact]
    public void IsMovieCollectionFolder_false_when_only_sample_is_extra_video()
    {
        var movie = Path.Combine(_settings.NasMoviesPath, "Kingsman The Golden Circle (2017)");
        Directory.CreateDirectory(movie);
        File.WriteAllText(Path.Combine(movie, "Kingsman The Golden Circle (2017).mkv"), new string('x', 1000));
        File.WriteAllText(Path.Combine(movie, "Kingsman The Golden Circle sample (2017).mkv"), "sample");

        Assert.False(MediaItemDetector.IsMovieCollectionFolder(movie, _settings));
    }

    [Fact]
    public void IsMovieContainerFolder_true_for_subfolder_collection()
    {
        var container = Path.Combine(_settings.PcMoviesPath, "Ice Age");
        Directory.CreateDirectory(container);
        var movie = Path.Combine(container, "Ice Age (2002)");
        Directory.CreateDirectory(movie);
        File.WriteAllText(Path.Combine(movie, "Ice Age (2002).mkv"), "x");

        Assert.True(MediaItemDetector.IsMovieContainerFolder(container, _settings));
    }

    [Fact]
    public void IsMovieContainerFolder_false_for_single_movie_folder()
    {
        var movie = Path.Combine(_settings.PcMoviesPath, "Alpha (2020)");
        Directory.CreateDirectory(movie);
        File.WriteAllText(Path.Combine(movie, "Alpha (2020).mkv"), "x");

        Assert.False(MediaItemDetector.IsMovieContainerFolder(movie, _settings));
    }

    [Fact]
    public void IsMovieContainerFolder_false_for_empty_folder()
    {
        var folder = Path.Combine(_settings.PcMoviesPath, "not-a-movie");
        Directory.CreateDirectory(folder);

        Assert.False(MediaItemDetector.IsMovieContainerFolder(folder, _settings));
    }

    [Fact]
    public void GetPrimaryVideoFile_ignores_sample_files()
    {
        var movie = Path.Combine(_settings.NasMoviesPath, "Kingsman The Golden Circle (2017)");
        Directory.CreateDirectory(movie);
        var main = Path.Combine(movie, "Kingsman The Golden Circle (2017).mkv");
        File.WriteAllText(main, new string('x', 1000));
        File.WriteAllText(Path.Combine(movie, "Kingsman The Golden Circle sample (2017).mkv"), "sample");

        Assert.Equal(main, MediaItemDetector.GetPrimaryVideoFile(movie, _settings));
    }

    [Fact]
    public void HasExternalSubtitles_true_when_matching_srt_exists()
    {
        var settings = CreateSettingsWithSidecars();
        var folder = Path.Combine(_settings.PcMoviesPath, "Movie (2020)");
        Directory.CreateDirectory(folder);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        File.WriteAllText(video, "x");
        File.WriteAllText(Path.Combine(folder, "Movie (2020).srt"), "subs");

        Assert.True(MediaItemDetector.HasExternalSubtitles(video, settings));
    }

    [Fact]
    public void HasExternalSubtitles_true_for_language_suffix_sidecar()
    {
        var settings = CreateSettingsWithSidecars();
        var folder = Path.Combine(_settings.PcMoviesPath, "Movie (2020)");
        Directory.CreateDirectory(folder);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        File.WriteAllText(video, "x");
        File.WriteAllText(Path.Combine(folder, "Movie (2020).en.srt"), "subs");

        Assert.True(MediaItemDetector.HasExternalSubtitles(video, settings));
    }

    [Fact]
    public void HasExternalSubtitles_false_when_only_nfo_exists()
    {
        var settings = CreateSettingsWithSidecars();
        var folder = Path.Combine(_settings.PcMoviesPath, "Movie (2020)");
        Directory.CreateDirectory(folder);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        File.WriteAllText(video, "x");
        File.WriteAllText(Path.Combine(folder, "Movie (2020).nfo"), "meta");

        Assert.False(MediaItemDetector.HasExternalSubtitles(video, settings));
    }

    [Fact]
    public void HasExternalSubtitles_false_when_no_sidecar()
    {
        var settings = CreateSettingsWithSidecars();
        var folder = Path.Combine(_settings.PcMoviesPath, "Movie (2020)");
        Directory.CreateDirectory(folder);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        File.WriteAllText(video, "x");

        Assert.False(MediaItemDetector.HasExternalSubtitles(video, settings));
    }

    private AppSettings CreateSettingsWithSidecars() => new()
    {
        PcMoviesPath = _settings.PcMoviesPath,
        PcSeriesPath = _settings.PcSeriesPath,
        NasMoviesPath = _settings.NasMoviesPath,
        NasShowsPath = _settings.NasShowsPath,
        VideoExtensions = _settings.VideoExtensions,
        SidecarExtensions = [".srt", ".vtt", ".nfo"]
    };

    [Fact]
    public void IsLooseMovieFile_true_for_video_directly_in_movies_root()
    {
        var video = Path.Combine(_settings.PcMoviesPath, "Inception (2010).mkv");
        File.WriteAllText(video, "x");

        Assert.True(MediaItemDetector.IsLooseMovieFile(video, _settings));
        Assert.Single(MediaItemDetector.GetLooseMovieFiles(_settings.PcMoviesPath, _settings));
    }

    [Fact]
    public void IsLooseMovieFile_false_for_video_in_movie_folder()
    {
        var folder = Path.Combine(_settings.PcMoviesPath, "Inception (2010)");
        Directory.CreateDirectory(folder);
        var video = Path.Combine(folder, "Inception (2010).mkv");
        File.WriteAllText(video, "x");

        Assert.False(MediaItemDetector.IsLooseMovieFile(video, _settings));
        Assert.Empty(MediaItemDetector.GetLooseMovieFiles(_settings.PcMoviesPath, _settings));
    }

    [Fact]
    public void IsLooseMovieFile_false_for_sample_in_movies_root()
    {
        var video = Path.Combine(_settings.PcMoviesPath, "Inception sample (2010).mkv");
        File.WriteAllText(video, "x");

        Assert.False(MediaItemDetector.IsLooseMovieFile(video, _settings));
    }
}
