using System.Globalization;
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
            if (TryParseTimestamp(end, out var endTime))
                last = endTime;
        }

        return last;
    }

    private static bool TryParseTimestamp(string value, out TimeSpan time)
    {
        time = default;
        var parts = value.Split(':');
        if (parts.Length != 3)
            return false;

        if (!int.TryParse(parts[0], out var hours))
            return false;
        if (!int.TryParse(parts[1], out var minutes))
            return false;

        var secondParts = parts[2].Split(',');
        if (secondParts.Length != 2)
            return false;

        if (!int.TryParse(secondParts[0], out var seconds))
            return false;
        if (!int.TryParse(secondParts[1], out var millis))
            return false;

        time = new TimeSpan(0, hours, minutes, seconds, millis);
        return true;
    }

    public static bool IsDurationMismatch(TimeSpan? videoDuration, TimeSpan? subtitleDuration, int warnMinutes)
    {
        if (videoDuration is null || subtitleDuration is null)
            return false;

        var delta = Math.Abs((videoDuration.Value - subtitleDuration.Value).TotalMinutes);
        return delta > warnMinutes;
    }

    [GeneratedRegex(@"(\d{2}:\d{2}:\d{2},\d{3})\s*-->\s*(\d{2}:\d{2}:\d{2},\d{3})", RegexOptions.Multiline)]
    private static partial Regex TimestampLineRegex();
}
