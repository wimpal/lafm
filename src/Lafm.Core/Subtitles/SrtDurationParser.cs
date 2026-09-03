using System.Text.RegularExpressions;

namespace Lafm.Core.Subtitles;

public static partial class SrtDurationParser
{
    public static TimeSpan? TryGetLastCueEnd(string srtContent)
    {
        if (string.IsNullOrWhiteSpace(srtContent))
            return null;

        TimeSpan? last = null;
        foreach (Match match in TimestampLineRegex().Matches(srtContent))
        {
            var end = match.Groups[2].Value;
            if (SrtTimestamp.TryParse(end, out var endTime))
                last = endTime;
        }

        return last;
    }

    public static bool IsDurationMismatch(TimeSpan? videoDuration, TimeSpan? subtitleDuration, int warnMinutes)
    {
        if (videoDuration is null || subtitleDuration is null)
            return false;

        var delta = Math.Abs((videoDuration.Value - subtitleDuration.Value).TotalMinutes);
        return delta > warnMinutes;
    }

    [GeneratedRegex(@"(\d{2}:\d{2}:\d{2}[,\.]\d{3})\s*-->\s*(\d{2}:\d{2}:\d{2}[,\.]\d{3})", RegexOptions.Multiline)]
    private static partial Regex TimestampLineRegex();
}
