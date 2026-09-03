namespace Lafm.Core.Subtitles;

public sealed record EmbeddedSubtitleStream(
    int StreamIndex,
    string? Language,
    string? Title,
    string CodecName,
    bool IsTextBased)
{
    private static readonly HashSet<string> TextCodecs = new(StringComparer.OrdinalIgnoreCase)
    {
        "subrip", "srt", "ass", "ssa", "webvtt", "mov_text", "text", "subtitle"
    };

    public static bool IsTextBasedCodec(string codecName) =>
        TextCodecs.Contains(codecName);

    public string DisplayCodec => IsTextBased ? CodecName : $"{CodecName} (bitmap)";
}
