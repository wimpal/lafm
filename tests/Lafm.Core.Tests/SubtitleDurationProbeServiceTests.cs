using System.Text;
using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class SubtitleDurationProbeServiceTests
{
    [Fact]
    public void FormatDurationOrDash_returns_dash_for_null()
    {
        Assert.Equal("—", VideoDurationProbe.FormatDurationOrDash(null));
    }

    [Fact]
    public void SubtitleContentCache_reuses_downloaded_bytes()
    {
        var cache = new SubtitleContentCache();
        var bytes = Encoding.UTF8.GetBytes("test");
        cache.Set(42, bytes);

        Assert.True(cache.TryGet(42, out var cached));
        Assert.Same(bytes, cached);
    }

    [Fact]
    public void Probe_parses_duration_from_cached_srt()
    {
        const string srt = """
            1
            00:00:01,000 --> 00:01:30,000
            Hello

            2
            00:01:30,000 --> 00:03:00,500
            Bye
            """;
        var bytes = Encoding.UTF8.GetBytes(srt);
        var cache = new SubtitleContentCache();
        cache.Set(7, bytes);
        var text = SubtitleDownloadService.DecodeSubtitleContent(bytes);
        var duration = SrtDurationParser.TryGetLastCueEnd(text);

        Assert.Equal(TimeSpan.FromSeconds(180.5), duration);
    }
}
