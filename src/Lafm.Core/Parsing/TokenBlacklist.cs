namespace Lafm.Core.Parsing;

public static class TokenBlacklist
{
    public static void Apply(IEnumerable<Token> tokens, IEnumerable<string> blacklist)
    {
        var entries = NormalizeEntries(blacklist);
        if (entries.Count == 0)
            return;

        foreach (var token in tokens)
        {
            if (token.Kind == TokenKind.Year)
                continue;

            if (IsBlacklisted(token.Text, entries))
                token.IsExcluded = true;
        }
    }

    public static bool IsBlacklisted(string tokenText, IEnumerable<string> blacklist) =>
        IsBlacklisted(tokenText, NormalizeEntries(blacklist));

    private static bool IsBlacklisted(string tokenText, IReadOnlyList<string> entries)
    {
        if (entries.Count == 0)
            return false;

        var normalized = NormalizeToken(tokenText);
        return entries.Any(entry => string.Equals(entry, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public static bool ContainsEntry(IEnumerable<string> blacklist, string entry)
    {
        var normalized = NormalizeToken(entry);
        return NormalizeEntries(blacklist).Any(e => string.Equals(e, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public static string NormalizeToken(string text) =>
        text.Trim().Trim('[', ']', '(', ')');

    private static List<string> NormalizeEntries(IEnumerable<string> blacklist) =>
        blacklist
            .Select(NormalizeToken)
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
}
