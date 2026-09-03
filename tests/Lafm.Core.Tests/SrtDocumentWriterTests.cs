using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class SrtDocumentWriterTests
{
    [Fact]
    public void Write_preserves_original_indices()
    {
        var cues = new List<SubtitleCue>
        {
            new("5", TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(4), "Hello"),
            new("10", TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(8), "World"),
        };

        var result = SrtDocumentWriter.Write(cues);

        Assert.Contains("5\r\n00:00:01,000 --> 00:00:04,000\r\nHello\r\n", result);
        Assert.Contains("10\r\n00:00:05,000 --> 00:00:08,000\r\nWorld\r\n", result);
    }

    [Fact]
    public void Write_generates_index_when_original_null()
    {
        var cues = new List<SubtitleCue>
        {
            new(null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(4), "Hello"),
        };

        var result = SrtDocumentWriter.Write(cues);

        Assert.StartsWith("1\r\n", result);
    }

    [Fact]
    public void Write_round_trips_through_parser()
    {
        const string srt = "1\r\n00:00:01,000 --> 00:00:04,000\r\nFirst line\r\n\r\n2\r\n00:58:10,500 --> 01:37:22,750\r\nSecond line\r\n";

        var cues = SrtDocumentParser.Parse(srt);
        var written = SrtDocumentWriter.Write(cues);
        var reparsed = SrtDocumentParser.Parse(written);

        Assert.Equal(cues.Count, reparsed.Count);
        for (var i = 0; i < cues.Count; i++)
        {
            Assert.Equal(cues[i].OriginalIndex, reparsed[i].OriginalIndex);
            Assert.Equal(cues[i].Start, reparsed[i].Start);
            Assert.Equal(cues[i].End, reparsed[i].End);
            Assert.Equal(cues[i].Text, reparsed[i].Text);
        }
    }

    [Fact]
    public void Write_formats_hours_correctly()
    {
        var cues = new List<SubtitleCue>
        {
            new("1", new TimeSpan(2, 15, 30) + TimeSpan.FromMilliseconds(123), new TimeSpan(2, 16, 0), "Late cue"),
        };

        var result = SrtDocumentWriter.Write(cues);

        Assert.Contains("02:15:30,123 --> 02:16:00,000", result);
    }
}
