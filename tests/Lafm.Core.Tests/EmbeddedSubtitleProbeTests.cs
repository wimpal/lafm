using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class EmbeddedSubtitleProbeTests
{
    [Fact]
    public void ParseStreamsJson_parses_text_and_bitmap_streams()
    {
        const string json = """
            {
                "streams": [
                    {
                        "index": 2,
                        "codec_name": "subrip",
                        "tags": {
                            "language": "eng",
                            "title": "English"
                        }
                    },
                    {
                        "index": 3,
                        "codec_name": "hdmv_pgs_subtitle",
                        "tags": {
                            "language": "eng",
                            "title": "English (PGS)"
                        }
                    }
                ]
            }
            """;

        var streams = EmbeddedSubtitleProbe.ParseStreamsJson(json);

        Assert.Equal(2, streams.Count);

        Assert.Equal(2, streams[0].StreamIndex);
        Assert.Equal("eng", streams[0].Language);
        Assert.Equal("English", streams[0].Title);
        Assert.Equal("subrip", streams[0].CodecName);
        Assert.True(streams[0].IsTextBased);

        Assert.Equal(3, streams[1].StreamIndex);
        Assert.Equal("hdmv_pgs_subtitle", streams[1].CodecName);
        Assert.False(streams[1].IsTextBased);
    }

    [Fact]
    public void ParseStreamsJson_handles_missing_tags()
    {
        const string json = """
            {
                "streams": [
                    {
                        "index": 2,
                        "codec_name": "ass"
                    }
                ]
            }
            """;

        var streams = EmbeddedSubtitleProbe.ParseStreamsJson(json);

        Assert.Single(streams);
        Assert.Null(streams[0].Language);
        Assert.Null(streams[0].Title);
        Assert.True(streams[0].IsTextBased);
    }

    [Fact]
    public void ParseStreamsJson_handles_empty_streams()
    {
        const string json = """{ "streams": [] }""";
        Assert.Empty(EmbeddedSubtitleProbe.ParseStreamsJson(json));
    }

    [Fact]
    public void ParseStreamsJson_handles_no_streams_key()
    {
        const string json = """{ "programs": [] }""";
        Assert.Empty(EmbeddedSubtitleProbe.ParseStreamsJson(json));
    }

    [Fact]
    public void ParseStreamsJson_multiple_text_codecs()
    {
        const string json = """
            {
                "streams": [
                    { "index": 2, "codec_name": "subrip", "tags": { "language": "eng" } },
                    { "index": 3, "codec_name": "ass", "tags": { "language": "jpn" } },
                    { "index": 4, "codec_name": "webvtt", "tags": { "language": "fre" } },
                    { "index": 5, "codec_name": "mov_text", "tags": { "language": "spa" } },
                    { "index": 6, "codec_name": "dvd_subtitle", "tags": { "language": "deu" } }
                ]
            }
            """;

        var streams = EmbeddedSubtitleProbe.ParseStreamsJson(json);

        Assert.Equal(5, streams.Count);
        Assert.True(streams[0].IsTextBased);  // subrip
        Assert.True(streams[1].IsTextBased);  // ass
        Assert.True(streams[2].IsTextBased);  // webvtt
        Assert.True(streams[3].IsTextBased);  // mov_text
        Assert.False(streams[4].IsTextBased); // dvd_subtitle
    }

    [Fact]
    public void BuildRemoveArgs_creates_correct_args()
    {
        var args = EmbeddedSubtitleProbe.BuildRemoveArgs(
            @"C:\video.mkv",
            [3, 5],
            @"C:\video.remux.mkv");

        Assert.Equal(["-v", "error", "-i", @"C:\video.mkv", "-map", "0",
            "-map", "-0:3", "-map", "-0:5", "-c", "copy", @"C:\video.remux.mkv"], args);
    }

    [Fact]
    public void BuildRemoveArgs_single_stream()
    {
        var args = EmbeddedSubtitleProbe.BuildRemoveArgs(
            @"C:\movie.mkv",
            [2],
            @"C:\movie.tmp.mkv");

        Assert.Contains("-map", args);
        Assert.Contains("-0:2", args);
        Assert.Equal(11, args.Count);
    }

    [Fact]
    public void IsTextBasedCodec_known_codecs()
    {
        Assert.True(EmbeddedSubtitleStream.IsTextBasedCodec("subrip"));
        Assert.True(EmbeddedSubtitleStream.IsTextBasedCodec("ass"));
        Assert.True(EmbeddedSubtitleStream.IsTextBasedCodec("ssa"));
        Assert.True(EmbeddedSubtitleStream.IsTextBasedCodec("webvtt"));
        Assert.True(EmbeddedSubtitleStream.IsTextBasedCodec("mov_text"));
        Assert.False(EmbeddedSubtitleStream.IsTextBasedCodec("hdmv_pgs_subtitle"));
        Assert.False(EmbeddedSubtitleStream.IsTextBasedCodec("dvd_subtitle"));
    }
}
