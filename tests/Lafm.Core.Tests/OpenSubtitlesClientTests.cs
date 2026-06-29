using System.Net;
using Lafm.Core.Settings;
using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public sealed class OpenSubtitlesClientTests
{
    [Fact]
    public void ParseSearchResults_maps_subtitle_fields()
    {
        var response = new OpenSubtitlesClient.SearchResponse
        {
            Data =
            [
                new OpenSubtitlesClient.SearchItem
                {
                    Attributes = new OpenSubtitlesClient.SubtitleAttributes
                    {
                        Language = "en",
                        Release = "WEBRip",
                        DownloadCount = 42,
                        FromTrusted = true,
                        HearingImpaired = false,
                        MachineTranslated = false,
                        AiTranslated = false,
                        FeatureDetails = new OpenSubtitlesClient.FeatureDetails
                        {
                            Title = "Test Movie",
                            Year = 2020
                        },
                        Files =
                        [
                            new OpenSubtitlesClient.SubtitleFile
                            {
                                FileId = 99,
                                FileName = "test.srt"
                            }
                        ]
                    }
                }
            ]
        };

        var results = OpenSubtitlesClient.ParseSearchResults(response, SubtitleMatchKind.Hash);

        var item = Assert.Single(results);
        Assert.Equal(99, item.FileId);
        Assert.Equal("en", item.Language);
        Assert.Equal("WEBRip", item.Release);
        Assert.Equal(42, item.DownloadCount);
        Assert.Equal("Test Movie", item.FeatureTitle);
        Assert.Equal(2020, item.FeatureYear);
        Assert.Equal(SubtitleMatchKind.Hash, item.MatchKind);
    }

    [Fact]
    public async Task SearchByHashAsync_parses_api_response()
    {
        const string body = """
            {
              "data": [
                {
                  "attributes": {
                    "language": "nl",
                    "release": "BluRay",
                    "download_count": 7,
                    "from_trusted": false,
                    "hearing_impaired": false,
                    "machine_translated": false,
                    "ai_translated": false,
                    "feature_details": { "title": "Dune", "year": 2021 },
                    "files": [ { "file_id": 123, "file_name": "dune.nl.srt" } ]
                  }
                }
              ]
            }
            """;

        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body)
            });
        var client = new OpenSubtitlesClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.opensubtitles.com/api/v1/") });
        var settings = new AppSettings { OpenSubtitlesApiKey = "test-key", SubtitleLanguages = ["nl"] };

        var results = await client.SearchByHashAsync("abc123", 1024, settings);

        var item = Assert.Single(results);
        Assert.Equal(123, item.FileId);
        Assert.Equal("nl", item.Language);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
