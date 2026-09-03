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
            PcDocumentariesPath = Path.Combine(_root, "docs"),
            PcSeriesPath = Path.Combine(_root, "series"),
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".nfo"]
        };

        Directory.CreateDirectory(_settings.PcMoviesPath);
        Directory.CreateDirectory(_settings.PcDocumentariesPath);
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
    public void Documentaries_root_returns_all_documentary_child_folders()
    {
        CreateDocumentaryFolder("Free Solo (2018)");
        CreateDocumentaryFolder("My Octopus Teacher (2020)");
        Directory.CreateDirectory(Path.Combine(_settings.PcDocumentariesPath, "not-a-doc"));

        var folders = TransferScopeResolver.ResolveFolders(_settings.PcDocumentariesPath, _settings);

        Assert.Equal(2, folders.Count);
        Assert.Contains(folders, f => f.EndsWith("Free Solo (2018)", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(folders, f => f.EndsWith("My Octopus Teacher (2020)", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Documentaries_root_returns_films_and_season_folders()
    {
        CreateDocumentaryFolder("Free Solo (2018)");
        var show = Path.Combine(_settings.PcDocumentariesPath, "Planet Earth");
        var season = Path.Combine(show, "Season 01");
        Directory.CreateDirectory(season);
        File.WriteAllText(Path.Combine(season, "Planet Earth - s01e01.mkv"), "x");

        var folders = TransferScopeResolver.ResolveFolders(_settings.PcDocumentariesPath, _settings);

        Assert.Equal(2, folders.Count);
        Assert.Contains(folders, f => f.EndsWith("Free Solo (2018)", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(folders, f => f.EndsWith("Season 01", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Selection_candidates_at_documentaries_root_include_films_and_shows()
    {
        CreateDocumentaryFolder("Free Solo (2018)");
        var show = Path.Combine(_settings.PcDocumentariesPath, "Planet Earth");
        Directory.CreateDirectory(Path.Combine(show, "Season 01"));
        File.WriteAllText(Path.Combine(show, "Season 01", "Planet Earth - s01e01.mkv"), "x");

        var folders = TransferScopeResolver.ResolveSelectionCandidates(_settings.PcDocumentariesPath, _settings);

        Assert.Equal(2, folders.Count);
        Assert.Contains(folders, f => f.EndsWith("Free Solo (2018)", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(folders, f => f.EndsWith("Planet Earth", StringComparison.OrdinalIgnoreCase));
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
    public void Selection_candidates_at_series_root_include_shows_and_flat_season_folders()
    {
        var showA = Path.Combine(_settings.PcSeriesPath, "Show A");
        var showB = Path.Combine(_settings.PcSeriesPath, "Show B");
        var flatSeason = Path.Combine(_settings.PcSeriesPath, "Invincible - Season 04");
        Directory.CreateDirectory(Path.Combine(showA, "Season 01"));
        Directory.CreateDirectory(Path.Combine(showA, "Season 02"));
        Directory.CreateDirectory(Path.Combine(showB, "Season 01"));
        Directory.CreateDirectory(flatSeason);
        File.WriteAllText(Path.Combine(showA, "Season 01", "Show A - s01e01.mkv"), "x");
        File.WriteAllText(Path.Combine(showB, "Season 01", "Show B - s01e01.mkv"), "x");
        File.WriteAllText(Path.Combine(flatSeason, "Invincible - s04e01.mkv"), "x");

        var folders = TransferScopeResolver.ResolveSelectionCandidates(_settings.PcSeriesPath, _settings);

        Assert.Equal(3, folders.Count);
        Assert.Contains(folders, f => f.EndsWith("Show A", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(folders, f => f.EndsWith("Show B", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(folders, f => f.EndsWith("Invincible - Season 04", StringComparison.OrdinalIgnoreCase));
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
    public void Selection_candidates_at_movies_root_include_movie_container_folders()
    {
        CreateMovieFolder("Alpha (2020)");
        var container = Path.Combine(_settings.PcMoviesPath, "Ice Age");
        Directory.CreateDirectory(container);
        CreateMovieFolderInParent(container, "Ice Age (2002)");
        CreateMovieFolderInParent(container, "Ice Age The Meltdown (2006)");

        var folders = TransferScopeResolver.ResolveSelectionCandidates(_settings.PcMoviesPath, _settings);

        Assert.Equal(2, folders.Count);
        Assert.Contains(folders, f => f.EndsWith("Alpha (2020)", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(folders, f => f.EndsWith("Ice Age", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Selection_candidates_for_movie_container_returns_container_folder()
    {
        var container = Path.Combine(_settings.PcMoviesPath, "Enola Holmes");
        Directory.CreateDirectory(container);
        CreateMovieFolderInParent(container, "Enola Holmes (2020)");
        CreateMovieFolderInParent(container, "Enola Holmes 2 (2022)");

        var folders = TransferScopeResolver.ResolveSelectionCandidates(container, _settings);

        Assert.Single(folders);
        Assert.EndsWith("Enola Holmes", folders[0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ResolveFolders_at_movies_root_includes_movie_container_folders()
    {
        var container = Path.Combine(_settings.PcMoviesPath, "Ice Age");
        Directory.CreateDirectory(container);
        CreateMovieFolderInParent(container, "Ice Age (2002)");

        var folders = TransferScopeResolver.ResolveFolders(_settings.PcMoviesPath, _settings);

        Assert.Single(folders);
        Assert.EndsWith("Ice Age", folders[0], StringComparison.OrdinalIgnoreCase);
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

    [Fact]
    public void Books_root_returns_all_top_level_folders()
    {
        _settings.PcBooksPath = Path.Combine(_root, "books");
        Directory.CreateDirectory(_settings.PcBooksPath);
        Directory.CreateDirectory(Path.Combine(_settings.PcBooksPath, "Dune"));
        Directory.CreateDirectory(Path.Combine(_settings.PcBooksPath, "Batman Comics"));
        File.WriteAllText(Path.Combine(_settings.PcBooksPath, "readme.txt"), "x");

        var folders = TransferScopeResolver.ResolveSelectionCandidates(_settings.PcBooksPath, _settings);

        Assert.Equal(2, folders.Count);
        Assert.Contains(folders, f => f.EndsWith("Dune", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(folders, f => f.EndsWith("Batman Comics", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Book_subfolder_returns_singleton_copy_candidate()
    {
        _settings.PcBooksPath = Path.Combine(_root, "books");
        var comic = Path.Combine(_settings.PcBooksPath, "Comics", "Issue 01");
        Directory.CreateDirectory(comic);
        File.WriteAllText(Path.Combine(comic, "issue.cbz"), "x");

        var folders = TransferScopeResolver.ResolveSelectionCandidates(comic, _settings);

        Assert.Single(folders);
        Assert.Equal(Path.GetFullPath(comic), folders[0]);
    }

    [Fact]
    public void GetJobTypeLabel_returns_book_for_books_paths()
    {
        _settings.PcBooksPath = Path.Combine(_root, "books");
        var book = Path.Combine(_settings.PcBooksPath, "Dune");
        Directory.CreateDirectory(book);

        Assert.Equal("book", TransferScopeResolver.GetJobTypeLabel(book, _settings));
    }

    private string CreateMovieFolder(string name)
    {
        var path = Path.Combine(_settings.PcMoviesPath, name);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "video.mkv"), "x");
        return path;
    }

    private string CreateDocumentaryFolder(string name)
    {
        var path = Path.Combine(_settings.PcDocumentariesPath, name);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "video.mkv"), "x");
        return path;
    }

    private static void CreateMovieFolderInParent(string parent, string name)
    {
        var path = Path.Combine(parent, name);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "video.mkv"), "x");
    }
}
