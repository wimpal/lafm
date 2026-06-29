using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.Core.Tests;

public class SubtitleIgnoreServiceTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;

    public SubtitleIgnoreServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-subtitle-ignore-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _settings = new AppSettings();
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void IsPathIgnored_true_for_exact_match()
    {
        var folder = Path.Combine(_root, "Movie (2020)");
        Directory.CreateDirectory(folder);
        SubtitleIgnoreService.AddIgnore(folder, _settings);

        Assert.True(SubtitleIgnoreService.IsPathIgnored(folder, _settings));
    }

    [Fact]
    public void IsVideoIgnored_true_when_show_folder_ignored()
    {
        var show = Path.Combine(_root, "Show Name");
        var season = Path.Combine(show, "Season 01");
        Directory.CreateDirectory(season);
        var video = Path.Combine(season, "Show Name - s01e01.mkv");
        File.WriteAllText(video, "x");
        SubtitleIgnoreService.AddIgnore(show, _settings);

        Assert.True(SubtitleIgnoreService.IsVideoIgnored(video, _settings));
    }

    [Fact]
    public void IsVideoIgnored_true_when_collection_folder_ignored()
    {
        var collection = Path.Combine(_root, "Collection");
        Directory.CreateDirectory(collection);
        var video = Path.Combine(collection, "Movie (2020).mkv");
        SubtitleIgnoreService.AddIgnore(collection, _settings);

        Assert.True(SubtitleIgnoreService.IsVideoIgnored(video, _settings));
    }

    [Fact]
    public void IsVideoIgnored_true_when_nested_movie_in_ignored_collection()
    {
        var collection = Path.Combine(_root, "Collection");
        var movie = Path.Combine(collection, "Movie (2020)");
        Directory.CreateDirectory(movie);
        var video = Path.Combine(movie, "Movie (2020).mkv");
        File.WriteAllText(video, "x");
        SubtitleIgnoreService.AddIgnore(collection, _settings);

        Assert.True(SubtitleIgnoreService.IsVideoIgnored(video, _settings));
    }

    [Fact]
    public void RemoveIgnore_clears_path()
    {
        var folder = Path.Combine(_root, "Movie (2020)");
        Directory.CreateDirectory(folder);
        SubtitleIgnoreService.AddIgnore(folder, _settings);
        SubtitleIgnoreService.RemoveIgnore(folder, _settings);

        Assert.False(SubtitleIgnoreService.IsPathIgnored(folder, _settings));
    }
}
