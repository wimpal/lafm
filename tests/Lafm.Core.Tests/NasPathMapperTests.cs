using Lafm.Core.Settings;
using Lafm.Core.Transfer;

namespace Lafm.Core.Tests;

public sealed class NasPathMapperTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;

    public NasPathMapperTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-nas-map-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);

        _settings = new AppSettings
        {
            PcMoviesPath = Path.Combine(_root, "pc-movies"),
            PcDocumentariesPath = Path.Combine(_root, "pc-docs"),
            PcSeriesPath = Path.Combine(_root, "pc-series"),
            NasMoviesPath = Path.Combine(_root, "nas-movies"),
            NasDocumentariesPath = Path.Combine(_root, "nas-docs"),
            NasShowsPath = Path.Combine(_root, "nas-shows"),
            VideoExtensions = [".mkv"]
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
    public void Default_movie_maps_to_matching_nas_relative_path()
    {
        var movie = Path.Combine(_settings.PcMoviesPath, "Film (2020)");
        Directory.CreateDirectory(movie);

        var dest = NasPathMapper.GetDefaultNasDestinationFolder(movie, _settings);

        Assert.Equal(Path.Combine(_settings.NasMoviesPath, "Film (2020)"), dest);
    }

    [Fact]
    public void Nas_parent_override_places_movie_under_selected_collection()
    {
        var movie = Path.Combine(_settings.PcMoviesPath, "Harry Potter 8 (2011)");
        Directory.CreateDirectory(movie);
        var collection = Path.Combine(_settings.NasMoviesPath, "Harry Potter Collection");
        Directory.CreateDirectory(collection);

        var dest = NasPathMapper.ResolveNasDestinationFolder(movie, _settings, collection);

        Assert.Equal(Path.Combine(collection, "Harry Potter 8 (2011)"), dest);
    }

    [Fact]
    public void Default_documentary_maps_to_matching_nas_relative_path()
    {
        var documentary = Path.Combine(_settings.PcDocumentariesPath, "Planet Earth (2006)");
        Directory.CreateDirectory(documentary);

        var dest = NasPathMapper.GetDefaultNasDestinationFolder(documentary, _settings);

        Assert.Equal(Path.Combine(_settings.NasDocumentariesPath, "Planet Earth (2006)"), dest);
    }

    [Fact]
    public void Default_season_parent_is_show_folder_on_nas()
    {
        var season = Path.Combine(_settings.PcSeriesPath, "Jack Ryan", "Season 03");
        Directory.CreateDirectory(season);

        var parent = NasPathMapper.GetDefaultNasParentFolder(season, _settings);

        Assert.Equal(Path.Combine(_settings.NasShowsPath, "Jack Ryan"), parent);
    }

    [Fact]
    public void Default_book_maps_to_matching_nas_relative_path()
    {
        _settings.PcBooksPath = Path.Combine(_root, "pc-books");
        _settings.NasBooksPath = Path.Combine(_root, "nas-books");
        Directory.CreateDirectory(_settings.PcBooksPath);
        Directory.CreateDirectory(_settings.NasBooksPath);

        var book = Path.Combine(_settings.PcBooksPath, "Dune");
        Directory.CreateDirectory(book);

        var dest = NasPathMapper.GetDefaultNasDestinationFolder(book, _settings);

        Assert.Equal(Path.Combine(_settings.NasBooksPath, "Dune"), dest);
    }

    [Fact]
    public void Nas_destination_resolver_lists_default_and_collection_folders()
    {
        var movie = Path.Combine(_settings.PcMoviesPath, "New Film (2020)");
        Directory.CreateDirectory(movie);
        var collection = Path.Combine(_settings.NasMoviesPath, "Harry Potter Collection");
        Directory.CreateDirectory(collection);
        Directory.CreateDirectory(Path.Combine(collection, "Existing Film"));

        var candidates = NasDestinationResolver.GetCandidates(movie, _settings);

        Assert.Contains(candidates, c => c.IsDefault);
        Assert.Contains(candidates, c =>
            string.Equals(c.FullPath, collection, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Nas_container_scan_finds_nested_collection_within_depth_limit()
    {
        var collection = Path.Combine(_settings.NasMoviesPath, "Collections", "Harry Potter Collection");
        Directory.CreateDirectory(collection);
        Directory.CreateDirectory(Path.Combine(collection, "Existing Film"));

        var containers = NasDestinationResolver.ScanNasContainerFolders(_settings.NasMoviesPath);

        Assert.Contains(containers, c =>
            string.Equals(c.FullPath, collection, StringComparison.OrdinalIgnoreCase));
    }
}
