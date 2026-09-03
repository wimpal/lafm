using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class SrtDocumentParserTests
{
    [Fact]
    public void Parse_basic_two_cues()
    {
        const string srt = "1\r\n00:00:01,000 --> 00:00:04,000\r\nFirst line\r\n\r\n2\r\n00:58:10,500 --> 01:37:22,750\r\nLast line\r\n";

        var cues = SrtDocumentParser.Parse(srt);

        Assert.Equal(2, cues.Count);
        Assert.Equal("1", cues[0].OriginalIndex);
        Assert.Equal(TimeSpan.FromSeconds(1), cues[0].Start);
        Assert.Equal(TimeSpan.FromSeconds(4), cues[0].End);
        Assert.Equal("First line", cues[0].Text);
        Assert.Equal("2", cues[1].OriginalIndex);
        Assert.Equal("Last line", cues[1].Text);
    }

    [Fact]
    public void Parse_multiline_text()
    {
        const string srt = "1\r\n00:00:01,000 --> 00:00:04,000\r\nLine one\r\nLine two\r\n\r\n";

        var cues = SrtDocumentParser.Parse(srt);

        Assert.Single(cues);
        Assert.Equal("Line one\nLine two", cues[0].Text);
    }

    [Fact]
    public void Parse_missing_index()
    {
        const string srt = "00:00:01,000 --> 00:00:04,000\r\nHello world\r\n";

        var cues = SrtDocumentParser.Parse(srt);

        Assert.Single(cues);
        Assert.Null(cues[0].OriginalIndex);
        Assert.Equal("Hello world", cues[0].Text);
    }

    [Fact]
    public void Parse_unix_newlines()
    {
        const string srt = "1\n00:00:01,000 --> 00:00:04,000\nHello\n\n2\n00:00:05,000 --> 00:00:08,000\nWorld\n";

        var cues = SrtDocumentParser.Parse(srt);

        Assert.Equal(2, cues.Count);
    }

    [Fact]
    public void Parse_dot_milliseconds()
    {
        const string srt = "1\r\n00:00:01.500 --> 00:00:04.200\r\nDot millis\r\n";

        var cues = SrtDocumentParser.Parse(srt);

        Assert.Single(cues);
        Assert.Equal(new TimeSpan(0, 0, 0, 1, 500), cues[0].Start);
        Assert.Equal(new TimeSpan(0, 0, 0, 4, 200), cues[0].End);
    }

    [Fact]
    public void Parse_preserves_html_tags()
    {
        const string srt = "1\r\n00:00:01,000 --> 00:00:04,000\r\n<i>Italic text</i>\r\n";

        var cues = SrtDocumentParser.Parse(srt);

        Assert.Single(cues);
        Assert.Equal("<i>Italic text</i>", cues[0].Text);
    }

    [Fact]
    public void Parse_trailing_cue_without_blank_line()
    {
        const string srt = "1\r\n00:00:01,000 --> 00:00:04,000\r\nOnly cue";

        var cues = SrtDocumentParser.Parse(srt);

        Assert.Single(cues);
        Assert.Equal("Only cue", cues[0].Text);
    }

    [Fact]
    public void Parse_bom_stripped_by_encoding_decode()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }
            .Concat(System.Text.Encoding.UTF8.GetBytes("1\r\n00:00:01,000 --> 00:00:04,000\r\nHello\r\n"))
            .ToArray();

        var text = SubtitleTextEncoding.Decode(bytes);
        var cues = SrtDocumentParser.Parse(text);

        Assert.Single(cues);
        Assert.Equal("Hello", cues[0].Text);
    }

    [Fact]
    public void Parse_empty_returns_empty()
    {
        Assert.Empty(SrtDocumentParser.Parse(""));
        Assert.Empty(SrtDocumentParser.Parse("   "));
    }
}
