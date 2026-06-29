using System.Text.RegularExpressions;

namespace Lafm.Core.Parsing;

public static partial class SmartExcludeRules
{
    private static readonly string[] ExactExcludes =
    [
        "REMASTERED", "REPACK", "PROPER", "EXTENDED", "UNRATED", "DIRECTORS", "INTERNAL",
        "WEBRip", "WEB-DL", "WEBDL", "BluRay", "BDRip", "DVDRip", "HDTV",
        "HDRip", "WEBRip", "AMZN", "NF", "DSNP", "IMDB", "TMDB"
    ];

    public static bool ShouldAutoExclude(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return true;

        var t = token.Trim();

        if (ResolutionRegex().IsMatch(t))
            return true;

        if (CodecRegex().IsMatch(t))
            return true;

        if (BracketOnlyNumericRegex().IsMatch(t))
            return true;

        if (ImdbStyleRatingRegex().IsMatch(t))
            return true;

        if (t.StartsWith('[') && t.EndsWith(']'))
            return true;

        if (ExactExcludes.Any(e => t.Equals(e, StringComparison.OrdinalIgnoreCase)))
            return true;

        if (t.Contains("1080p", StringComparison.OrdinalIgnoreCase)
            || t.Contains("2160p", StringComparison.OrdinalIgnoreCase)
            || t.Contains("720p", StringComparison.OrdinalIgnoreCase))
            return true;

        if (IsRomanNumeral(t))
            return false;

        if (t.Length <= 6 && IsAllUpperReleaseGroup(t))
            return true;

        return false;
    }

    public static bool IsRomanNumeral(string token)
    {
        var t = token.Trim();
        if (t.Length is 0 or > 6)
            return false;

        if (!RomanNumeralCharsRegex().IsMatch(t))
            return false;

        return TryParseRomanNumeral(t, out var value) && value is > 0 and <= 30;
    }

    private static bool TryParseRomanNumeral(string input, out int value)
    {
        value = 0;
        var t = input.ToUpperInvariant();

        for (var i = 0; i < t.Length; i++)
        {
            var current = RomanDigitValue(t[i]);
            if (current == 0)
                return false;

            if (i + 1 < t.Length)
            {
                var next = RomanDigitValue(t[i + 1]);
                if (next > current)
                {
                    value += next - current;
                    i++;
                    continue;
                }
            }

            value += current;
        }

        return value > 0;
    }

    private static int RomanDigitValue(char c) => c switch
    {
        'I' => 1,
        'V' => 5,
        'X' => 10,
        'L' => 50,
        'C' => 100,
        'D' => 500,
        'M' => 1000,
        _ => 0
    };

    private static bool IsAllUpperReleaseGroup(string t)
    {
        if (t.Length is 0 or 1 or > 6)
            return false;

        var letters = t.Where(char.IsLetter).ToList();
        if (letters.Count < 2)
            return false;

        return letters.All(char.IsUpper);
    }

    public static bool IsYearCandidate(string token)
    {
        var t = token.Trim();
        if (YearInParensRegex().Match(t) is { Success: true } m)
            return int.TryParse(m.Groups[1].Value, out var y) && y is >= 1900 and <= 2099;

        if (PlainYearRegex().IsMatch(t) && int.TryParse(t, out var year))
            return year is >= 1900 and <= 2099;

        return false;
    }

    public static int? ParseYear(string token)
    {
        var t = token.Trim();
        if (YearInParensRegex().Match(t) is { Success: true } m
            && int.TryParse(m.Groups[1].Value, out var y1))
            return y1;

        if (PlainYearRegex().IsMatch(t) && int.TryParse(t, out var y2))
            return y2;

        return null;
    }

    [GeneratedRegex(@"^\[(\d{1,3})\]$", RegexOptions.IgnoreCase)]
    private static partial Regex BracketOnlyNumericRegex();

    [GeneratedRegex(@"^(?:\d{3,4}p|4K|8K)$", RegexOptions.IgnoreCase)]
    private static partial Regex ResolutionRegex();

    [GeneratedRegex(@"^(?:x\d{3}|H\.?264|H\.?265|HEVC|AVC|XviD|AAC[\d.]*|DD5\.?1|5\.1|7\.1|Atmos)$", RegexOptions.IgnoreCase)]
    private static partial Regex CodecRegex();

    [GeneratedRegex(@"^\((\d{4})\)$")]
    private static partial Regex YearInParensRegex();

    [GeneratedRegex(@"^\d{4}$")]
    private static partial Regex PlainYearRegex();

    [GeneratedRegex(@"^\d{1,2}\.\d$")]
    private static partial Regex ImdbStyleRatingRegex();

    [GeneratedRegex(@"^[IVXLCDM]+$", RegexOptions.IgnoreCase)]
    private static partial Regex RomanNumeralCharsRegex();

}
