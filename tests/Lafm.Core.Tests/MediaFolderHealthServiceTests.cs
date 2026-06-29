using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.Core.Tests;

public class MediaFolderHealthServiceTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;
    private readonly MediaFolderHealthService _service = new();

    public MediaFolderHealthServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-health-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _settings = new AppSettings
        {
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".srt", ".nfo"]
        };
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void ScanSyncIssues_missing_year_when_folder_and_file_have_no_year()
    {
        var folder = Path.Combine(_root, "Inception");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Inception.mkv"), "x");

        var issues = _service.ScanSyncIssues(folder, MediaSelectionKind.MovieFolder, _settings);

        Assert.Equal(MediaFolderIssue.MissingYear, issues);
    }

    [Fact]
    public void ScanSyncIssues_no_issue_when_folder_has_year()
    {
        var folder = Path.Combine(_root, "Inception (2010)");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Inception.mkv"), "x");

        var issues = _service.ScanSyncIssues(folder, MediaSelectionKind.MovieFolder, _settings);

        Assert.Equal(MediaFolderIssue.None, issues);
    }

    [Fact]
    public void ScanSyncIssues_no_issue_when_video_has_year()
    {
        var folder = Path.Combine(_root, "Inception");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Inception (2010).mkv"), "x");

        var issues = _service.ScanSyncIssues(folder, MediaSelectionKind.MovieFolder, _settings);

        Assert.Equal(MediaFolderIssue.None, issues);
    }

    [Fact]
    public void ScanSyncIssues_ignores_season_folders_for_year()
    {
        var folder = Path.Combine(_root, "Season 01");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Show - s01e01.mkv"), "x");

        var issues = _service.ScanSyncIssues(folder, MediaSelectionKind.SeasonFolder, _settings);

        Assert.Equal(MediaFolderIssue.None, issues);
    }

    [Fact]
    public void FormatIssueTooltip_lists_all_issues()
    {
        var tooltip = MediaFolderHealthService.FormatIssueTooltip(
            MediaFolderIssue.MissingYear | MediaFolderIssue.MissingSubtitles);

        Assert.Contains("Missing year", tooltip);
        Assert.Contains("Missing subtitles", tooltip);
        Assert.Contains("Subtitles in subfolder", MediaFolderHealthService.FormatIssueTooltip(
            MediaFolderIssue.MisplacedSubtitles));
    }

    [Fact]
    public async Task AnyMissingSubtitlesAsync_false_when_sidecar_in_subfolder()
    {
        var folder = Path.Combine(_root, "Movie (2020)");
        var subs = Path.Combine(folder, "subs");
        Directory.CreateDirectory(subs);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        File.WriteAllText(video, "x");
        File.WriteAllText(Path.Combine(subs, "Movie (2020).srt"), "subs");

        var missing = await _service.AnyMissingSubtitlesAsync(
            folder, MediaSelectionKind.MovieFolder, _settings);

        Assert.False(missing);
    }

    [Fact]
    public async Task AnyMisplacedSubtitlesAsync_true_when_sidecar_in_subfolder()
    {
        var folder = Path.Combine(_root, "Movie (2020)");
        var subs = Path.Combine(folder, "subs");
        Directory.CreateDirectory(subs);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        File.WriteAllText(video, "x");
        File.WriteAllText(Path.Combine(subs, "Movie (2020).srt"), "subs");

        var misplaced = await _service.AnyMisplacedSubtitlesAsync(
            folder, MediaSelectionKind.MovieFolder, _settings);

        Assert.True(misplaced);
    }

    [Fact]
    public async Task AnyMissingSubtitlesAsync_false_when_sidecar_exists()
    {
        var folder = Path.Combine(_root, "Movie (2020)");
        Directory.CreateDirectory(folder);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        File.WriteAllText(video, "x");
        File.WriteAllText(Path.Combine(folder, "Movie (2020).srt"), "subs");

        var missing = await _service.AnyMissingSubtitlesAsync(
            folder, MediaSelectionKind.MovieFolder, _settings);

        Assert.False(missing);
    }

    [Fact]
    public void ScanDescendantSyncIssues_finds_missing_year_in_collection_subfolder()
    {
        var settings = new AppSettings
        {
            PcMoviesPath = _root,
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".srt"]
        };
        var collection = Path.Combine(_root, "Fast Collection");
        var movie = Path.Combine(collection, "Fast One");
        Directory.CreateDirectory(movie);
        File.WriteAllText(Path.Combine(movie, "Fast One.mkv"), "x");

        var issues = _service.ScanDescendantSyncIssues(collection, settings);

        Assert.Equal(MediaFolderIssue.MissingYear, issues);
    }

    [Fact]
    public void EnumerateDescendantMediaFolders_finds_nested_movie_folders()
    {
        var settings = new AppSettings
        {
            PcMoviesPath = _root,
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".srt"]
        };
        var collection = Path.Combine(_root, "Fast Collection");
        var movie = Path.Combine(collection, "Fast One (2001)");
        Directory.CreateDirectory(movie);
        File.WriteAllText(Path.Combine(movie, "Fast One (2001).mkv"), "x");

        var folders = MediaFolderHealthService.EnumerateDescendantMediaFolders(collection, settings).ToList();

        Assert.Single(folders);
        Assert.Equal(movie, folders[0].Path, StringComparer.OrdinalIgnoreCase);
    }
}
