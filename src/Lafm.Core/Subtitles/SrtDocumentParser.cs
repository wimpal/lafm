using System.Text.RegularExpressions;

namespace Lafm.Core.Subtitles;

public static partial class SrtDocumentParser
{
    public static List<SubtitleCue> Parse(string srtContent)
    {
        var cues = new List<SubtitleCue>();
        if (string.IsNullOrWhiteSpace(srtContent))
            return cues;

        var blocks = BlankLineRegex().Split(srtContent.TrimEnd());

        foreach (var block in blocks)
        {
            var trimmed = block.Trim();
            if (string.IsNullOrEmpty(trimmed))
                continue;

            var cue = TryParseBlock(trimmed);
            if (cue is not null)
                cues.Add(cue);
        }

        return cues;
    }

    private static SubtitleCue? TryParseBlock(string block)
    {
        var lines = block.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);

        int timingLineIndex = -1;
        for (var i = 0; i < lines.Length; i++)
        {
            if (TimestampLineRegex().IsMatch(lines[i]))
            {
                timingLineIndex = i;
                break;
            }
        }

        if (timingLineIndex < 0)
            return null;

        string? originalIndex = null;
        if (timingLineIndex > 0)
        {
            var indexCandidate = string.Join("\n", lines[..timingLineIndex]).Trim();
            if (!string.IsNullOrEmpty(indexCandidate))
                originalIndex = indexCandidate;
        }

        var timingMatch = TimestampLineRegex().Match(lines[timingLineIndex]);
        if (!SrtTimestamp.TryParse(timingMatch.Groups[1].Value, out var start))
            return null;
        if (!SrtTimestamp.TryParse(timingMatch.Groups[2].Value, out var end))
            return null;

        var textLines = lines[(timingLineIndex + 1)..];
        var text = string.Join("\n", textLines);

        return new SubtitleCue(originalIndex, start, end, text);
    }

    [GeneratedRegex(@"(?:\r?\n){2,}|\r{2,}")]
    private static partial Regex BlankLineRegex();

    [GeneratedRegex(@"(\d{2}:\d{2}:\d{2}[,\.]\d{3})\s*-->\s*(\d{2}:\d{2}:\d{2}[,\.]\d{3})")]
    private static partial Regex TimestampLineRegex();
}
