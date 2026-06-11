namespace Lafm.Core.Naming;

public static class PathSanitizer
{
    private static readonly char[] InvalidChars = Path.GetInvalidFileNameChars();

    public static string SanitizeFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Untitled";

        var sanitized = name;
        foreach (var c in InvalidChars)
            sanitized = sanitized.Replace(c, ' ');

        sanitized = sanitized.Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(sanitized) ? "Untitled" : sanitized;
    }
}
