using System.Text.RegularExpressions;
using Lafm.Core.Parsing;

namespace Lafm.Core.Naming;

public sealed class MovieNamingResult
{
    public required string BaseName { get; init; }
    public bool MissingYearWarning { get; init; }
}

public static partial class MovieNamingBuilder
{
    public static MovieNamingResult Build(
        IEnumerable<Token> tokens,
        int? overrideYear = null,
        NamingProfile? profile = null)
    {
        profile ??= NamingProfile.Default;
        var title = FilenameTokenizer.GetTitleFromTokens(tokens);
        var year = overrideYear ?? FilenameTokenizer.GetYearFromTokens(tokens);

        if (string.IsNullOrWhiteSpace(title))
            title = "Untitled";

        title = PathSanitizer.SanitizeFileName(title);

        var missingYear = year is null;
        var baseName = profile.FormatMovie(title, year);

        return new MovieNamingResult
        {
            BaseName = PathSanitizer.CapitalizeFirstLetter(PathSanitizer.SanitizeFileName(baseName)),
            MissingYearWarning = missingYear
        };
    }

    public static string ApplyYearOverride(string name, int? year, NamingProfile? profile = null)
    {
        profile ??= NamingProfile.Default;
        var title = StripYearSuffixes(name);
        return PathSanitizer.CapitalizeFirstLetter(profile.FormatMovie(title, year));
    }

    public static string StripYearSuffixes(string name)
    {
        var trimmed = name.Trim();
        while (TrailingParenNumberRegex().IsMatch(trimmed))
        {
            var match = TrailingParenNumberRegex().Match(trimmed);
            trimmed = trimmed[..match.Index].TrimEnd();
        }

        return trimmed;
    }

    public static bool TryParseYearInput(string? input, out int? year)
    {
        year = null;
        if (string.IsNullOrWhiteSpace(input))
            return true;

        if (input.Length != 4 || !int.TryParse(input, out var parsed))
            return false;

        year = parsed;
        return true;
    }

    [GeneratedRegex(@"\(\d+\)$")]
    private static partial Regex TrailingParenNumberRegex();
}
