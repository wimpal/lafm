using Lafm.Core.Settings;
using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class SubtitleSidecarPathBuilderTests
{
    [Fact]
    public void Build_adds_language_before_extension()
    {
        var path = SubtitleSidecarPathBuilder.Build(@"C:\Movies\Movie (2020)\Movie (2020).mkv", "en");

        Assert.Equal(@"C:\Movies\Movie (2020)\Movie (2020).en.srt", path);
    }
}
