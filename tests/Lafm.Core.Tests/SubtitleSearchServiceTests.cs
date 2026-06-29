using Lafm.Core.Settings;
using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class SubtitleSearchServiceTests
{
    private readonly AppSettings _settings = new()
    {
        SubtitleLanguages = ["en", "nl"]
    };

    [Fact]
    public void RankResults_prefers_hash_match_and_trusted()
    {
        var results = new[]
        {
            new SubtitleSearchResult
            {
                FileId = 1,
                Language = "en",
                MatchKind = SubtitleMatchKind.Metadata,
                DownloadCount = 1000,
                FromTrusted = false
            },
            new SubtitleSearchResult
            {
                FileId = 2,
                Language = "en",
                MatchKind = SubtitleMatchKind.Hash,
                DownloadCount = 10,
                FromTrusted = true
            },
            new SubtitleSearchResult
            {
                FileId = 3,
                Language = "nl",
                MatchKind = SubtitleMatchKind.Metadata,
                DownloadCount = 5000,
                FromTrusted = true
            }
        };

        var ranked = SubtitleSearchService.RankResults(results, _settings, includeMachineTranslated: true);

        Assert.Equal(2, ranked[0].FileId);
        Assert.Equal(3, ranked[1].FileId);
    }

    [Fact]
    public void RankResults_excludes_machine_translated_by_default()
    {
        var results = new[]
        {
            new SubtitleSearchResult
            {
                FileId = 1,
                Language = "en",
                MatchKind = SubtitleMatchKind.Hash,
                MachineTranslated = true
            },
            new SubtitleSearchResult
            {
                FileId = 2,
                Language = "en",
                MatchKind = SubtitleMatchKind.Metadata
            }
        };

        var ranked = SubtitleSearchService.RankResults(results, _settings, includeMachineTranslated: false);

        Assert.Single(ranked);
        Assert.Equal(2, ranked[0].FileId);
    }
}
