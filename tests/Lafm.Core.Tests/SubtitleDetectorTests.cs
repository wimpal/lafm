using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.Core.Tests;

public class SubtitleDetectorTests : IDisposable
{
    private readonly string _root;

    public SubtitleDetectorTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-subtitle-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public async Task HasSubtitlesAsync_true_when_external_sidecar_in_subfolder()
    {
        var settings = new AppSettings
        {
            SidecarExtensions = [".srt", ".vtt", ".nfo"],
            VideoExtensions = [".mkv"]
        };
        var subs = Path.Combine(_root, "subs");
        Directory.CreateDirectory(subs);
        var video = Path.Combine(_root, "Movie (2020).mkv");
        File.WriteAllText(video, "x");
        File.WriteAllText(Path.Combine(subs, "Movie (2020).srt"), "subs");

        var has = await SubtitleDetector.HasSubtitlesAsync(video, settings);

        Assert.True(has);
    }

    [Fact]
    public async Task HasSubtitlesAsync_true_when_external_sidecar_exists()
    {
        var settings = new AppSettings
        {
            SidecarExtensions = [".srt", ".vtt", ".nfo"],
            VideoExtensions = [".mkv"]
        };
        var video = Path.Combine(_root, "Movie (2020).mkv");
        File.WriteAllText(video, "x");
        File.WriteAllText(Path.Combine(_root, "Movie (2020).srt"), "subs");

        var has = await SubtitleDetector.HasSubtitlesAsync(video, settings);

        Assert.True(has);
    }

    [Fact]
    public async Task HasSubtitlesAsync_false_when_no_sidecar_and_no_ffprobe()
    {
        var settings = new AppSettings
        {
            SidecarExtensions = [".srt"],
            VideoExtensions = [".mkv"]
        };
        var video = Path.Combine(_root, "Movie (2020).mkv");
        File.WriteAllText(video, "x");

        if (SubtitleDetector.IsFfprobeAvailable())
            return;

        var has = await SubtitleDetector.HasSubtitlesAsync(video, settings);

        Assert.False(has);
    }

    [Fact]
    public async Task HasEmbeddedSubtitlesAsync_false_for_missing_file()
    {
        var has = await SubtitleDetector.HasEmbeddedSubtitlesAsync(Path.Combine(_root, "missing.mkv"));

        Assert.False(has);
    }
}
