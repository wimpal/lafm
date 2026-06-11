using Lafm.Core.Media;
using Lafm.Core.Settings;
using Lafm.Core.Transfer;

namespace Lafm.Core.Tests;

public class TransferScopeResolverTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;

    public TransferScopeResolverTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-transfer-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);

        _settings = new AppSettings
        {
            PcMoviesPath = Path.Combine(_root, "movies"),
            PcSeriesPath = Path.Combine(_root, "series"),
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".nfo"]
        };

        Directory.CreateDirectory(_settings.PcMoviesPath);
        Directory.CreateDirectory(_settings.PcSeriesPath);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void Movies_root_returns_all_movie_child_folders()
    {
        CreateMovieFolder("Alpha (2020)");
        CreateMovieFolder("Beta (2021)");
        Directory.CreateDirectory(Path.Combine(_settings.PcMoviesPath, "not-a-movie"));

        var folders = TransferScopeResolver.ResolveFolders(_settings.PcMoviesPath, _settings);

        Assert.Equal(2, folders.Count);
        Assert.Contains(folders, f => f.EndsWith("Alpha (2020)", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(folders, f => f.EndsWith("Beta (2021)", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Single_movie_folder_returns_singleton()
    {
        var movie = CreateMovieFolder("Solo (2019)");

        var folders = TransferScopeResolver.ResolveFolders(movie, _settings);

        Assert.Single(folders);
        Assert.Equal(Path.GetFullPath(movie), folders[0]);
    }

    [Fact]
    public void Empty_movies_root_returns_empty_list()
    {
        var folders = TransferScopeResolver.ResolveFolders(_settings.PcMoviesPath, _settings);
        Assert.Empty(folders);
    }

    [Fact]
    public void Series_root_returns_season_folders_under_shows()
    {
        var show = Path.Combine(_settings.PcSeriesPath, "My Show");
        var season = Path.Combine(show, "Season 01");
        Directory.CreateDirectory(season);
        File.WriteAllText(Path.Combine(season, "My Show - s01e01.mkv"), "x");

        var folders = TransferScopeResolver.ResolveFolders(_settings.PcSeriesPath, _settings);

        Assert.Single(folders);
        Assert.EndsWith("Season 01", folders[0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Selection_candidates_at_series_root_return_show_folders_only()
    {
        var showA = Path.Combine(_settings.PcSeriesPath, "Show A");
        var showB = Path.Combine(_settings.PcSeriesPath, "Show B");
        Directory.CreateDirectory(Path.Combine(showA, "Season 01"));
        Directory.CreateDirectory(Path.Combine(showA, "Season 02"));
        Directory.CreateDirectory(Path.Combine(showB, "Season 01"));
        File.WriteAllText(Path.Combine(showA, "Season 01", "Show A - s01e01.mkv"), "x");
        File.WriteAllText(Path.Combine(showB, "Season 01", "Show B - s01e01.mkv"), "x");

        var folders = TransferScopeResolver.ResolveSelectionCandidates(_settings.PcSeriesPath, _settings);

        Assert.Equal(2, folders.Count);
        Assert.Contains(folders, f => f.EndsWith("Show A", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(folders, f => f.EndsWith("Show B", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Selection_candidates_at_movies_root_return_movie_folders_only()
    {
        CreateMovieFolder("Alpha (2020)");
        CreateMovieFolder("Beta (2021)");

        var folders = TransferScopeResolver.ResolveSelectionCandidates(_settings.PcMoviesPath, _settings);

        Assert.Equal(2, folders.Count);
        Assert.Contains(folders, f => f.EndsWith("Alpha (2020)", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(folders, f => f.EndsWith("Beta (2021)", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Selection_candidates_for_single_show_returns_show_folder()
    {
        var show = Path.Combine(_settings.PcSeriesPath, "My Show");
        Directory.CreateDirectory(Path.Combine(show, "Season 01"));
        File.WriteAllText(Path.Combine(show, "Season 01", "My Show - s01e01.mkv"), "x");

        var folders = TransferScopeResolver.ResolveSelectionCandidates(show, _settings);

        Assert.Single(folders);
        Assert.EndsWith("My Show", folders[0], StringComparison.OrdinalIgnoreCase);
    }

    private string CreateMovieFolder(string name)
    {
        var path = Path.Combine(_settings.PcMoviesPath, name);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "video.mkv"), "x");
        return path;
    }
}
