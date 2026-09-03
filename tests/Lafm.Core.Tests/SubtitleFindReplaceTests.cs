using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class SubtitleFindReplaceTests
{
    private static List<SubtitleCue> MakeCues(params string[] texts) =>
        texts.Select((t, i) => new SubtitleCue((i + 1).ToString(), TimeSpan.Zero, TimeSpan.FromSeconds(1), t)).ToList();

    [Fact]
    public void FindNext_finds_in_first_cue()
    {
        var cues = MakeCues("Hello world", "Goodbye");
        var result = SubtitleFindReplace.FindNext(cues, "world", false);
        Assert.NotNull(result);
        Assert.Equal(0, result.Value.CueIndex);
        Assert.Equal(6, result.Value.CharIndex);
    }

    [Fact]
    public void FindNext_case_insensitive()
    {
        var cues = MakeCues("Hello World");
        var result = SubtitleFindReplace.FindNext(cues, "hello", false);
        Assert.NotNull(result);
        Assert.Equal(0, result.Value.CharIndex);
    }

    [Fact]
    public void FindNext_case_sensitive_no_match()
    {
        var cues = MakeCues("Hello World");
        var result = SubtitleFindReplace.FindNext(cues, "hello", true);
        Assert.Null(result);
    }

    [Fact]
    public void FindNext_wraps_around()
    {
        var cues = MakeCues("AAA", "BBB", "CCC");
        var result = SubtitleFindReplace.FindNext(cues, "AAA", false, startCueIndex: 1);
        Assert.NotNull(result);
        Assert.Equal(0, result.Value.CueIndex);
    }

    [Fact]
    public void ReplaceAll_replaces_all_occurrences()
    {
        var cues = MakeCues("teh cat", "teh dog and teh fish");
        var count = SubtitleFindReplace.ReplaceAll(cues, "teh", "the", false);
        Assert.Equal(3, count);
        Assert.Equal("the cat", cues[0].Text);
        Assert.Equal("the dog and the fish", cues[1].Text);
    }

    [Fact]
    public void ReplaceAll_case_sensitive()
    {
        var cues = MakeCues("Teh cat", "teh dog");
        var count = SubtitleFindReplace.ReplaceAll(cues, "teh", "the", matchCase: true);
        Assert.Equal(1, count);
        Assert.Equal("Teh cat", cues[0].Text);
        Assert.Equal("the dog", cues[1].Text);
    }

    [Fact]
    public void ReplaceSingle_replaces_at_position()
    {
        var cue = new SubtitleCue("1", TimeSpan.Zero, TimeSpan.FromSeconds(1), "Hello wrold");
        SubtitleFindReplace.ReplaceSingle(cue, 6, 5, "world");
        Assert.Equal("Hello world", cue.Text);
    }
}
