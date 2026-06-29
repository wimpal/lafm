using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.Core.Tests;

public sealed class PreApplyHealthChecklistServiceTests
{
    private readonly PreApplyHealthChecklistService _service = new();
    private readonly AppSettings _settings = new() { OpenSubtitlesApiKey = "key" };

    [Fact]
    public void BuildForMovie_includes_relocate_when_misplaced()
    {
        var checklist = _service.BuildForMovie(@"c:\movie", false, false, false, true, _settings);

        Assert.Contains(checklist.Actions, a => a.Kind == PreApplyHealthActionKind.RelocateSubtitles);
        Assert.True(checklist.Actions.First(a => a.Kind == PreApplyHealthActionKind.RelocateSubtitles).IsSelected);
    }

    [Fact]
    public void BuildForMovie_includes_download_when_missing_subtitles()
    {
        var checklist = _service.BuildForMovie(@"c:\movie", false, true, false, false, _settings);

        Assert.Contains(checklist.Actions, a => a.Kind == PreApplyHealthActionKind.DownloadSubtitles);
    }

    [Fact]
    public void BuildForMovie_selects_ignore_missing_subtitles_by_default()
    {
        var checklist = _service.BuildForMovie(@"c:\movie", false, true, false, false, _settings);

        var ignore = Assert.Single(checklist.Actions, a => a.Kind == PreApplyHealthActionKind.IgnoreMissingSubtitles);
        Assert.True(ignore.IsSelected);
    }
}
