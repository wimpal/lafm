namespace Lafm.Core.Subtitles;

public static class SrtTimestamp
{
    public static bool TryParse(string value, out TimeSpan time)
    {
        time = default;
        var parts = value.Split(':');
        if (parts.Length != 3)
            return false;

        if (!int.TryParse(parts[0], out var hours))
            return false;
        if (!int.TryParse(parts[1], out var minutes))
            return false;

        var secondParts = parts[2].Split([',', '.']);
        if (secondParts.Length != 2)
            return false;

        if (!int.TryParse(secondParts[0], out var seconds))
            return false;
        if (!int.TryParse(secondParts[1], out var millis))
            return false;

        time = new TimeSpan(0, hours, minutes, seconds, millis);
        return true;
    }

    public static string Format(TimeSpan time)
    {
        var hours = (int)time.TotalHours;
        return $"{hours:D2}:{time.Minutes:D2}:{time.Seconds:D2},{time.Milliseconds:D3}";
    }
}
