using System.Text;
using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class SubtitleDownloadServiceTests
{
    [Fact]
    public void DecodeSubtitleContent_reads_plain_utf8()
    {
        var bytes = Encoding.UTF8.GetBytes("hello");
        var text = SubtitleDownloadService.DecodeSubtitleContent(bytes);
        Assert.Equal("hello", text);
    }
}
