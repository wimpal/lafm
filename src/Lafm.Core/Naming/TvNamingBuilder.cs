using System.Text.RegularExpressions;
using Lafm.Core.Parsing;

namespace Lafm.Core.Naming;

public static partial class TvNamingBuilder
{
    public static string? TryParseEpisodeCode(string fileName)
    {
        var match = FilenameTokenizer.EpisodeRegex().Match(Path.GetFileNameWithoutExtension(fileName));
        if (!match.Success)
            return null;

        var season = int.Parse(match.Groups[1].Value);
        var episode = int.Parse(match.Groups[2].Value);
        return $"s{season:D2}e{episode:D2}";
    }

    public static string BuildEpisodeFileName(
        string showName,
        string episodeCode,
        string extension,
        string? episodeTitle = null)
    {
        showName = PathSanitizer.SanitizeFileName(showName.Trim());
        var baseName = string.IsNullOrWhiteSpace(episodeTitle)
            ? $"{showName} - {episodeCode}"
            : $"{showName} - {episodeCode} - {PathSanitizer.SanitizeFileName(episodeTitle.Trim())}";

        return PathSanitizer.SanitizeFileName(baseName) + extension;
    }

    public static string NormalizeSeasonFolderName(string folderName)
    {
        var name = folderName.Trim();
        var seasonMatch = SeasonFolderRegex().Match(name);
        if (seasonMatch.Success)
        {
            var n = int.Parse(seasonMatch.Groups[1].Value);
            return $"Season {n:D2}";
        }

        var sMatch = ShortSeasonRegex().Match(name);
        if (sMatch.Success)
        {
            var n = int.Parse(sMatch.Groups[1].Value);
            return $"Season {n:D2}";
        }

        return PathSanitizer.SanitizeFileName(name);
    }

    public static int? TryParseSeasonNumber(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var trimmed = text.Trim();
        if (SeasonFolderRegex().Match(trimmed) is { Success: true } exactSeason)
            return int.Parse(exactSeason.Groups[1].Value);

        if (ShortSeasonRegex().Match(trimmed) is { Success: true } exactShort)
            return int.Parse(exactShort.Groups[1].Value);

        if (EmbeddedSeasonRegex().Match(text) is { Success: true } embeddedSeason)
            return int.Parse(embeddedSeason.Groups[1].Value);

        if (EmbeddedShortSeasonRegex().Match(text) is { Success: true } embeddedShort)
            return int.Parse(embeddedShort.Groups[1].Value);

        return null;
    }

    public static string BuildSeasonFolderName(string showName, int seasonNumber)
    {
        showName = PathSanitizer.SanitizeFileName(showName.Trim());
        return $"{showName} - Season {seasonNumber:D2}";
    }

    public static string SuggestSeasonFolderName(string folderName, string showName)
    {
        var seasonNumber = TryParseSeasonNumber(folderName) ?? 1;
        return BuildSeasonFolderName(showName, seasonNumber);
    }

    public static string NormalizeSeasonFolderName(string folderName, string showName)
    {
        var seasonNumber = TryParseSeasonNumber(folderName);
        if (seasonNumber is not null)
            return BuildSeasonFolderName(showName, seasonNumber.Value);

        return PathSanitizer.SanitizeFileName(folderName.Trim());
    }

    public static string InferShowNameFromTokens(IEnumerable<Token> tokens)
    {
        var title = FilenameTokenizer.GetTitleFromTokens(tokens);
        return string.IsNullOrWhiteSpace(title) ? "Unknown Show" : PathSanitizer.SanitizeFileName(title);
    }

    public static string InferShowNameFromFileName(string fileNameWithoutExtension)
    {
        var tokens = FilenameTokenizer.Tokenize(fileNameWithoutExtension);
        var episodeMatch = FilenameTokenizer.EpisodeRegex().Match(fileNameWithoutExtension);
        if (episodeMatch.Success)
        {
            var idx = fileNameWithoutExtension.IndexOf(episodeMatch.Value, StringComparison.OrdinalIgnoreCase);
            if (idx > 0)
            {
                var prefix = fileNameWithoutExtension[..idx].TrimEnd('.', ' ', '-');
                var prefixTokens = FilenameTokenizer.Tokenize(prefix);
                var name = FilenameTokenizer.GetTitleFromTokens(prefixTokens);
                if (!string.IsNullOrWhiteSpace(name))
                    return PathSanitizer.SanitizeFileName(name);
            }
        }

        return InferShowNameFromTokens(tokens);
    }

    public static string? TryInferEpisodeTitle(string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var episodeMatch = FilenameTokenizer.EpisodeRegex().Match(stem);
        if (!episodeMatch.Success)
            return null;

        var remainder = stem[(episodeMatch.Index + episodeMatch.Length)..];
        remainder = remainder.TrimStart(' ', '-', '.', '_');
        if (string.IsNullOrWhiteSpace(remainder))
            return null;

        remainder = StripTrailingReleaseBlocks(remainder).Trim();
        if (string.IsNullOrWhiteSpace(remainder))
            return null;

        var titleParts = new List<string>();
        foreach (var part in SplitTitleParts(remainder))
        {
            if (FilenameTokenizer.EpisodeRegex().IsMatch(part))
                continue;

            if (SmartExcludeRules.ShouldAutoExclude(part))
                break;

            titleParts.Add(part);
        }

        if (titleParts.Count == 0)
            return null;

        var title = string.Join(" ", titleParts);
        return string.IsNullOrWhiteSpace(title) ? null : title;
    }

    private static string StripTrailingReleaseBlocks(string text)
    {
        while (true)
        {
            var changed = false;

            var paren = TrailingParenBlockRegex().Match(text);
            if (paren.Success && LooksLikeReleaseInfo(paren.Groups[1].Value))
            {
                text = text[..paren.Index].TrimEnd();
                changed = true;
            }

            var bracket = TrailingBracketBlockRegex().Match(text);
            if (bracket.Success && LooksLikeReleaseInfo(bracket.Groups[1].Value))
            {
                text = text[..bracket.Index].TrimEnd();
                changed = true;
            }

            if (!changed)
                break;
        }

        return text;
    }

    private static bool LooksLikeReleaseInfo(string content)
    {
        var pieces = content.Split([' ', '.', '-'], StringSplitOptions.RemoveEmptyEntries);
        return pieces.Any(p => SmartExcludeRules.ShouldAutoExclude(p));
    }

    private static IEnumerable<string> SplitTitleParts(string remainder)
    {
        if (remainder.Contains(" - ", StringComparison.Ordinal))
        {
            var segment = remainder.Split(" - ", 2, StringSplitOptions.None)[0].Trim();
            if (segment.Contains('.'))
            {
                foreach (var part in segment.Split('.'))
                {
                    var trimmed = part.Trim();
                    if (!string.IsNullOrWhiteSpace(trimmed))
                        yield return trimmed;
                }

                yield break;
            }

            if (!string.IsNullOrWhiteSpace(segment))
                yield return segment;

            yield break;
        }

        foreach (var part in remainder.Split('.'))
        {
            var trimmed = part.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed))
                yield return trimmed;
        }
    }

    [GeneratedRegex(@"\s*\(([^)]*)\)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex TrailingParenBlockRegex();

    [GeneratedRegex(@"\s*\[([^\]]*)\]\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex TrailingBracketBlockRegex();

    [GeneratedRegex(@"^Season\s*(\d{1,2})$", RegexOptions.IgnoreCase)]
    private static partial Regex SeasonFolderRegex();

    [GeneratedRegex(@"^S(\d{1,2})$", RegexOptions.IgnoreCase)]
    private static partial Regex ShortSeasonRegex();

    [GeneratedRegex(@"\bSeason\s*(\d{1,2})\b", RegexOptions.IgnoreCase)]
    private static partial Regex EmbeddedSeasonRegex();

    [GeneratedRegex(@"\bS(\d{1,2})\b(?![Ee]\d)", RegexOptions.IgnoreCase)]
    private static partial Regex EmbeddedShortSeasonRegex();
}
