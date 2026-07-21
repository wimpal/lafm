using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.Core.Tests;

public sealed class MediaPathGuardTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;

    public MediaPathGuardTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-guard-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        var movies = Path.Combine(_root, "Movies");
        var docs = Path.Combine(_root, "Documentaries");
        var series = Path.Combine(_root, "Series");
        Directory.CreateDirectory(movies);
        Directory.CreateDirectory(docs);
        Directory.CreateDirectory(series);

        _settings = new AppSettings
        {
            PcMoviesPath = movies,
            PcDocumentariesPath = docs,
            PcSeriesPath = series
        };
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void IsConfiguredRoot_matches_movies_documentaries_and_series_roots()
    {
        Assert.True(MediaPathGuard.IsConfiguredRoot(_settings.PcMoviesPath, _settings));
        Assert.True(MediaPathGuard.IsConfiguredRoot(_settings.PcDocumentariesPath, _settings));
        Assert.True(MediaPathGuard.IsConfiguredRoot(_settings.PcSeriesPath, _settings));
        Assert.False(MediaPathGuard.IsConfiguredRoot(Path.Combine(_settings.PcMoviesPath, "Film"), _settings));
    }

    [Fact]
    public void IsValidMove_rejects_move_into_descendant()
    {
        var parent = Path.Combine(_settings.PcMoviesPath, "Franchise");
        var child = Path.Combine(parent, "Part 1");
        Directory.CreateDirectory(parent);
        Directory.CreateDirectory(child);

        Assert.False(MediaPathGuard.IsValidMove(parent, child, _settings, out var error));
        Assert.Contains("descendant", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void IsValidMove_rejects_cross_root_move()
    {
        var movie = Path.Combine(_settings.PcMoviesPath, "Film");
        Directory.CreateDirectory(movie);

        Assert.False(MediaPathGuard.IsValidMove(movie, _settings.PcSeriesPath, _settings, out var error));
        Assert.Contains("library roots", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void IsValidMove_allows_move_within_same_root()
    {
        var source = Path.Combine(_settings.PcMoviesPath, "Film");
        var destParent = Path.Combine(_settings.PcMoviesPath, "Box Set");
        Directory.CreateDirectory(source);
        Directory.CreateDirectory(destParent);

        Assert.True(MediaPathGuard.IsValidMove(source, destParent, _settings, out _));
    }
}
