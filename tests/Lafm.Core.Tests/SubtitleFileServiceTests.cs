using System.Text;
using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class SubtitleFileServiceTests : IDisposable
{
    private readonly string _tempDir;

    public SubtitleFileServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"lafm_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private string WriteSrt(string name, string content)
    {
        var path = Path.Combine(_tempDir, name);
        File.WriteAllText(path, content, Encoding.UTF8);
        return path;
    }

    [Fact]
    public void Load_parses_srt_file()
    {
        var path = WriteSrt("test.srt", "1\r\n00:00:01,000 --> 00:00:04,000\r\nHello\r\n");

        var result = SubtitleFileService.Load(path);

        Assert.Single(result.Cues);
        Assert.Equal("Hello", result.Cues[0].Text);
        Assert.NotNull(result.Snapshot);
    }

    [Fact]
    public void Save_writes_file()
    {
        var path = WriteSrt("test.srt", "1\r\n00:00:01,000 --> 00:00:04,000\r\nHello\r\n");
        var result = SubtitleFileService.Load(path);
        result.Cues[0].Text = "World";

        SubtitleFileService.Save(path, result.Cues, result.Snapshot);

        var reloaded = SubtitleFileService.Load(path);
        Assert.Equal("World", reloaded.Cues[0].Text);
    }

    [Fact]
    public void Save_throws_when_file_deleted()
    {
        var path = WriteSrt("test.srt", "1\r\n00:00:01,000 --> 00:00:04,000\r\nHello\r\n");
        var result = SubtitleFileService.Load(path);
        File.Delete(path);

        Assert.Throws<InvalidOperationException>(() =>
            SubtitleFileService.Save(path, result.Cues, result.Snapshot));
    }

    [Fact]
    public void Save_throws_when_file_modified_externally()
    {
        var path = WriteSrt("test.srt", "1\r\n00:00:01,000 --> 00:00:04,000\r\nHello\r\n");
        var result = SubtitleFileService.Load(path);

        Thread.Sleep(50);
        File.WriteAllText(path, "1\r\n00:00:01,000 --> 00:00:04,000\r\nChanged externally\r\n", Encoding.UTF8);

        Assert.Throws<InvalidOperationException>(() =>
            SubtitleFileService.Save(path, result.Cues, result.Snapshot));
    }

    [Fact]
    public void Load_throws_for_missing_file()
    {
        Assert.Throws<FileNotFoundException>(() =>
            SubtitleFileService.Load(Path.Combine(_tempDir, "nonexistent.srt")));
    }
}
