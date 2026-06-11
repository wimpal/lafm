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

        var result = _service.ApplyMovieRename(folder, "New Name (2020)", _settings);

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

        var result = _service.ApplyMovieRename(folder, "New Collection", _settings);

        Assert.True(result.Success, result.ErrorMessage);
        var newFolder = Path.Combine(_root, "New Collection");
        Assert.True(Directory.Exists(newFolder));
        Assert.True(File.Exists(Path.Combine(newFolder, "Movie.One.2001.mkv")));
        Assert.True(File.Exists(Path.Combine(newFolder, "Movie.Two.2002.mp4")));
        Assert.False(File.Exists(Path.Combine(newFolder, "New Collection.mkv")));
        Assert.False(File.Exists(Path.Combine(newFolder, "New Collection.mp4")));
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

        var result = _service.ApplyShowFolderRename(show, "New Show Name (2018)");

        Assert.True(result.Success, result.ErrorMessage);
        var newShow = Path.Combine(seriesRoot, "New Show Name (2018)");
        Assert.True(Directory.Exists(newShow));
        Assert.True(Directory.Exists(Path.Combine(newShow, "Season 01")));
        Assert.False(Directory.Exists(show));
    }

}
