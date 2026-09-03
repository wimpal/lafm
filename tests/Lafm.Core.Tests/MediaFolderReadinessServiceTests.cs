using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.Core.Tests;

public sealed class MediaFolderReadinessServiceTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;
    private readonly MediaFolderReadinessService _service = new();

    public MediaFolderReadinessServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-readiness-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _settings = new AppSettings
        {
            PcMoviesPath = _root,
            VideoExtensions = [".mkv", ".mp4"]
        };
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void Probe_ready_when_folder_has_unlocked_video()
    {
        var folder = Path.Combine(_root, "Ready Movie (2020)");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Ready Movie (2020).mkv"), "video");

        var result = _service.Probe(folder, _settings);

        Assert.False(result.IsBusy);
    }

    [Fact]
    public void Probe_busy_when_incomplete_part_file_present()
    {
        var folder = Path.Combine(_root, "Downloading (2020)");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Downloading (2020).mkv.part"), "partial");

        var result = _service.Probe(folder, _settings);

        Assert.True(result.IsBusy);
        Assert.Contains("incomplete", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Downloading (2020).mkv.part", result.BusyFileName);
    }

    [Fact]
    public void Probe_busy_when_qbittorrent_marker_present()
    {
        var folder = Path.Combine(_root, "Torrent (2021)");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Torrent (2021).mkv.!qB"), "partial");

        var result = _service.Probe(folder, _settings);

        Assert.True(result.IsBusy);
    }

    [Fact]
    public void Probe_busy_when_video_file_is_locked()
    {
        var folder = Path.Combine(_root, "Locked (2019)");
        Directory.CreateDirectory(folder);
        var video = Path.Combine(folder, "Locked (2019).mkv");
        File.WriteAllText(video, "video");

        using var lockStream = new FileStream(video, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var result = _service.Probe(folder, _settings);

        Assert.True(result.IsBusy);
        Assert.Contains("in use", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("file.mkv.part", true)]
    [InlineData("file.!qB", true)]
    [InlineData("file.!ut", true)]
    [InlineData("file.crdownload", true)]
    [InlineData("file.mkv", false)]
    [InlineData("file.nfo", false)]
    public void Incomplete_download_suffix_detection(string fileName, bool expected)
    {
        Assert.Equal(expected, MediaFolderReadinessService.IsIncompleteDownloadFileName(fileName));
    }
}
