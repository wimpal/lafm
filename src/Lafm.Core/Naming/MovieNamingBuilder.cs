using Lafm.Core.Parsing;

namespace Lafm.Core.Naming;

public sealed class MovieNamingResult
{
    public required string BaseName { get; init; }
    public bool MissingYearWarning { get; init; }
}

public static class MovieNamingBuilder
{
    public static MovieNamingResult Build(IEnumerable<Token> tokens, int? overrideYear = null)
    {
        var title = FilenameTokenizer.GetTitleFromTokens(tokens);
        var year = overrideYear ?? FilenameTokenizer.GetYearFromTokens(tokens);

        if (string.IsNullOrWhiteSpace(title))
            title = "Untitled";

        title = PathSanitizer.SanitizeFileName(title);

        var missingYear = year is null;
        var baseName = year is null
            ? title
            : $"{title} ({year})";

        return new MovieNamingResult
        {
            BaseName = PathSanitizer.SanitizeFileName(baseName),
            MissingYearWarning = missingYear
        };
    }
}
