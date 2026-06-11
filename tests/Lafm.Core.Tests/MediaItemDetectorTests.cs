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
            PcSeriesPath = Path.Combine(_root, "pc-series"),
            NasMoviesPath = Path.Combine(_root, "nas-movies"),
            NasShowsPath = Path.Combine(_root, "nas-shows"),
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".nfo"]
        };

        Directory.CreateDirectory(_settings.PcMoviesPath);
        Directory.CreateDirectory(_settings.PcSeriesPath);
        Directory.CreateDirectory(_settings.NasMoviesPath);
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
    public void ClassifyPath_pc_movie_still_works()
    {
        var movie = Path.Combine(_settings.PcMoviesPath, "Alpha (2020)");
        Directory.CreateDirectory(movie);
        File.WriteAllText(Path.Combine(movie, "Alpha (2020).mkv"), "x");

        var kind = MediaItemDetector.ClassifyPath(movie, _settings);

        Assert.Equal(MediaSelectionKind.MovieFolder, kind);
    }
}
