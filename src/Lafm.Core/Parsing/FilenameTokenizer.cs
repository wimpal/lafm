using System.Text.RegularExpressions;

namespace Lafm.Core.Parsing;

public static partial class FilenameTokenizer
{
    public static List<Token> Tokenize(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return [];

        var rawParts = SplitIntoParts(input);
        var tokens = new List<Token>();
        int? year = null;

        foreach (var part in rawParts)
        {
            if (string.IsNullOrWhiteSpace(part))
                continue;

            var text = part.Trim();
            if (EpisodeRegex().IsMatch(text))
            {
                tokens.Add(new Token(text, false, TokenKind.Episode));
                continue;
            }

            if (SmartExcludeRules.IsYearCandidate(text))
            {
                year ??= SmartExcludeRules.ParseYear(text);
                var excluded = true;
                tokens.Add(new Token(text, excluded, TokenKind.Year));
                continue;
            }

            var autoExclude = SmartExcludeRules.ShouldAutoExclude(text);
            var kind = autoExclude ? TokenKind.Quality : TokenKind.Title;
            tokens.Add(new Token(text, autoExclude, kind));
        }

        if (year is not null)
        {
            foreach (var t in tokens.Where(t => t.Kind == TokenKind.Year))
                t.IsExcluded = true;
        }

        return tokens;
    }

    private static IEnumerable<string> SplitIntoParts(string input)
    {
        var segments = new List<string>();
        var current = new System.Text.StringBuilder();
        for (var i = 0; i < input.Length; i++)
        {
            if (IsSingleDigitDecimalDot(input, i))
            {
                current.Append(input[i]);
                continue;
            }

            if (input[i] == '.')
            {
                if (current.Length > 0)
                {
                    segments.Add(current.ToString());
                    current.Clear();
                }
                continue;
            }

            current.Append(input[i]);
        }

        if (current.Length > 0)
            segments.Add(current.ToString());

        foreach (var segment in segments)
        {
            if (string.IsNullOrWhiteSpace(segment))
                continue;

            foreach (var part in SplitSegment(segment))
                yield return part;
        }
    }

    private static IEnumerable<string> SplitSegment(string segment)
    {
        var results = new List<string>();
        var i = 0;
        var input = segment;
        while (i < input.Length)
        {
            if (input[i] is ' ')
            {
                i++;
                continue;
            }

            if (input[i] is '(' or '[')
            {
                var close = input[i] == '(' ? ')' : ']';
                var end = input.IndexOf(close, i);
                if (end < 0)
                {
                    results.Add(input[i..]);
                    break;
                }

                results.Add(input.Substring(i, end - i + 1));
                i = end + 1;
                continue;
            }

            var start = i;
            while (i < input.Length)
            {
                if (input[i] is ' ' or '(' or '[')
                    break;

                if (input[i] == '.' && IsSingleDigitDecimalDot(input, i))
                {
                    i++;
                    continue;
                }

                if (input[i] == '.')
                    break;

                i++;
            }

            if (i == start)
            {
                i++;
                continue;
            }

            var chunk = input[start..i];
            if (chunk.Contains('-'))
            {
                foreach (var piece in chunk.Split('-', StringSplitOptions.RemoveEmptyEntries))
                    results.Add(piece);
            }
            else
                results.Add(chunk);
        }

        return results;
    }

    private static bool IsSingleDigitDecimalDot(string input, int dotIndex)
    {
        if (dotIndex <= 0 || dotIndex >= input.Length - 1)
            return false;

        if (!char.IsDigit(input[dotIndex - 1]) || !char.IsDigit(input[dotIndex + 1]))
            return false;

        return dotIndex < 2 || !char.IsDigit(input[dotIndex - 2]);
    }

    public static string GetTitleFromTokens(IEnumerable<Token> tokens) =>
        string.Join(" ", tokens
            .Where(t => !t.IsExcluded && t.Kind is not TokenKind.Year and not TokenKind.Episode)
            .Select(t => t.Text));

    public static int? GetYearFromTokens(IEnumerable<Token> tokens)
    {
        foreach (var t in tokens.Where(t => t.Kind == TokenKind.Year))
        {
            var y = SmartExcludeRules.ParseYear(t.Text);
            if (y is not null)
                return y;
        }

        return null;
    }

    [GeneratedRegex(@"\b[sS]?(\d{1,2})[eE](\d{1,2})\b", RegexOptions.IgnoreCase)]
    public static partial Regex EpisodeRegex();
}
