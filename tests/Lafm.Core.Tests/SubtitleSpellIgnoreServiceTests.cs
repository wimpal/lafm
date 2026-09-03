using Lafm.Core.Settings;
using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class SubtitleSpellIgnoreServiceTests : IDisposable
{
    private readonly AppSettings _settings = new();
    private readonly string _tempDir;

    public SubtitleSpellIgnoreServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "lafm-spell-ignore-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void GetWords_returns_empty_for_unknown_video()
    {
        var words = SubtitleSpellIgnoreService.GetWords(@"C:\Videos\Movie.mkv", _settings);
        Assert.Empty(words);
    }

    [Fact]
    public void AddWord_adds_and_deduplicates_case_insensitively()
    {
        var video = @"C:\Videos\Movie.mkv";

        Assert.True(SubtitleSpellIgnoreService.AddWord(video, "Krem", _settings));
        Assert.False(SubtitleSpellIgnoreService.AddWord(video, "krem", _settings));
        Assert.False(SubtitleSpellIgnoreService.AddWord(video, "KREM", _settings));

        var words = SubtitleSpellIgnoreService.GetWords(video, _settings);
        Assert.Single(words);
        Assert.Equal("Krem", words[0]);
    }

    [Fact]
    public void AddWord_trims_whitespace_and_rejects_empty()
    {
        var video = @"C:\Videos\Movie.mkv";

        Assert.False(SubtitleSpellIgnoreService.AddWord(video, "", _settings));
        Assert.False(SubtitleSpellIgnoreService.AddWord(video, "   ", _settings));
        Assert.True(SubtitleSpellIgnoreService.AddWord(video, "  Krem  ", _settings));

        var words = SubtitleSpellIgnoreService.GetWords(video, _settings);
        Assert.Single(words);
        Assert.Equal("Krem", words[0]);
    }

    [Fact]
    public void Words_are_isolated_per_video()
    {
        var video1 = @"C:\Videos\Movie1.mkv";
        var video2 = @"C:\Videos\Movie2.mkv";

        SubtitleSpellIgnoreService.AddWord(video1, "Krem", _settings);
        SubtitleSpellIgnoreService.AddWord(video2, "Oren", _settings);

        Assert.Equal(["Krem"], SubtitleSpellIgnoreService.GetWords(video1, _settings));
        Assert.Equal(["Oren"], SubtitleSpellIgnoreService.GetWords(video2, _settings));
    }

    [Fact]
    public void WriteLexFile_creates_file_with_words()
    {
        var video = @"C:\Videos\Movie.mkv";
        SubtitleSpellIgnoreService.AddWord(video, "Krem", _settings);
        SubtitleSpellIgnoreService.AddWord(video, "Oren", _settings);

        var lexPath = SubtitleSpellIgnoreService.WriteLexFile(video, _settings);

        Assert.True(File.Exists(lexPath));
        var lines = File.ReadAllLines(lexPath);
        Assert.Equal(["Krem", "Oren"], lines);
    }

    [Fact]
    public void GetLexFilePath_is_stable_for_same_video()
    {
        var video = @"C:\Videos\Movie.mkv";
        var path1 = SubtitleSpellIgnoreService.GetLexFilePath(video);
        var path2 = SubtitleSpellIgnoreService.GetLexFilePath(video);
        Assert.Equal(path1, path2);
    }

    [Fact]
    public void GetLexFilePath_differs_for_different_videos()
    {
        var path1 = SubtitleSpellIgnoreService.GetLexFilePath(@"C:\Videos\Movie1.mkv");
        var path2 = SubtitleSpellIgnoreService.GetLexFilePath(@"C:\Videos\Movie2.mkv");
        Assert.NotEqual(path1, path2);
    }

    [Fact]
    public void AddGlobalWord_adds_and_deduplicates()
    {
        Assert.True(SubtitleSpellIgnoreService.AddGlobalWord("gotta", _settings));
        Assert.False(SubtitleSpellIgnoreService.AddGlobalWord("Gotta", _settings));
        Assert.False(SubtitleSpellIgnoreService.AddGlobalWord("  gotta  ", _settings));
        Assert.False(SubtitleSpellIgnoreService.AddGlobalWord("", _settings));

        var words = SubtitleSpellIgnoreService.GetGlobalWords(_settings);
        Assert.Single(words);
        Assert.Equal("gotta", words[0]);
    }

    [Fact]
    public void WriteLexFile_merges_global_and_per_video_words()
    {
        var video = @"C:\Videos\Movie.mkv";
        SubtitleSpellIgnoreService.AddGlobalWord("gotta", _settings);
        SubtitleSpellIgnoreService.AddWord(video, "Krem", _settings);

        var lexPath = SubtitleSpellIgnoreService.WriteLexFile(video, _settings);
        var lines = File.ReadAllLines(lexPath);

        Assert.Contains("gotta", lines);
        Assert.Contains("Krem", lines);
        Assert.Equal(2, lines.Length);
    }

    [Fact]
    public void Global_words_not_duplicated_when_also_in_per_video()
    {
        var video = @"C:\Videos\Movie.mkv";
        SubtitleSpellIgnoreService.AddGlobalWord("Krem", _settings);
        SubtitleSpellIgnoreService.AddWord(video, "krem", _settings);

        var lexPath = SubtitleSpellIgnoreService.WriteLexFile(video, _settings);
        var lines = File.ReadAllLines(lexPath);

        Assert.Single(lines);
    }
}
