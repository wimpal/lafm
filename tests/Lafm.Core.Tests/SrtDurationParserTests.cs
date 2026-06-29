using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class SrtDurationParserTests
{
    [Fact]
    public void TryGetLastCueEnd_returns_last_timestamp()
    {
        const string srt = """
            1
            00:00:01,000 --> 00:00:04,000
            First line

            2
            00:58:10,500 --> 01:37:22,750
            Last line
            """;

        var duration = SrtDurationParser.TryGetLastCueEnd(srt);

        Assert.NotNull(duration);
        Assert.Equal(new TimeSpan(0, 1, 37, 22, 750), duration.Value);
    }

    [Fact]
    public void IsDurationMismatch_true_when_delta_exceeds_threshold()
    {
        var video = TimeSpan.FromMinutes(100);
        var subtitle = TimeSpan.FromMinutes(90);

        Assert.True(SrtDurationParser.IsDurationMismatch(video, subtitle, warnMinutes: 3));
    }

    [Fact]
    public void IsDurationMismatch_false_when_close_enough()
    {
        var video = TimeSpan.FromMinutes(100);
        var subtitle = TimeSpan.FromMinutes(99);

        Assert.False(SrtDurationParser.IsDurationMismatch(video, subtitle, warnMinutes: 3));
    }
}
