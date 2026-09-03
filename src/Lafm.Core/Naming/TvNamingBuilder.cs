using System.Text.RegularExpressions;
using Lafm.Core.Parsing;

namespace Lafm.Core.Naming;

public static partial class TvNamingBuilder
{
    public static string FormatEpisodeCode(int season, int episode) =>
        $"s{season:D2}e{episode:D2}";

    /// <summary>
    /// Parses sXXeYY from a file name. When <paramref name="folderSeasonNumber"/> is set,
    /// that season is used instead of the season in the file name (or the s01 default for
    /// bare E01-style markers) so Jellyfin matches the season folder.
    /// </summary>
    public static string? TryParseEpisodeCode(string fileName, int? folderSeasonNumber = null)
    {
        var episode = TryParseEpisodeNumber(fileName);
        if (episode is null)
            return null;

        var season = folderSeasonNumber
            ?? TryParseSeasonFromFileName(fileName)
            ?? 1;
        return FormatEpisodeCode(season, episode.Value);
    }

    public static int? TryResolveFolderSeasonNumber(string? seasonFolderName, string? seasonFolderPath = null)
    {
        if (!string.IsNullOrWhiteSpace(seasonFolderName)
            && TryParseSeasonNumber(seasonFolderName) is { } fromName)
            return fromName;

        if (string.IsNullOrWhiteSpace(seasonFolderPath))
            return null;

        var folderName = Path.GetFileName(
            seasonFolderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return string.IsNullOrWhiteSpace(folderName) ? null : TryParseSeasonNumber(folderName);
    }

    public static string? TryParseEpisodeCodeForFolder(
        string fileName,
        string? seasonFolderName,
        string? seasonFolderPath = null) =>
        TryParseEpisodeCode(fileName, TryResolveFolderSeasonNumber(seasonFolderName, seasonFolderPath));

    public static int? TryParseEpisodeNumber(string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var match = FilenameTokenizer.EpisodeRegex().Match(stem);
        if (match.Success)
            return int.Parse(match.Groups[2].Value);

        var bare = FilenameTokenizer.BareEpisodeRegex().Match(stem);
        if (bare.Success)
            return int.Parse(bare.Groups[1].Value);

        return null;
    }

    public static int? TryParseSeasonFromFileName(string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var match = FilenameTokenizer.EpisodeRegex().Match(stem);
        if (match.Success)
            return int.Parse(match.Groups[1].Value);

        if (FilenameTokenizer.BareEpisodeRegex().IsMatch(stem))
            return 1;

        return null;
    }

    public static int? TryInferSeasonNumberFromFileNames(IEnumerable<string?> fileNames)
    {
        int? season = null;
        foreach (var fileName in fileNames)
        {
            if (string.IsNullOrEmpty(fileName))
                continue;

            var parsed = TryParseSeasonFromFileName(fileName);
            if (parsed is null)
                continue;

            if (season is null)
                season = parsed;
            else if (season != parsed)
                return season;
        }

        return season;
    }

    public static string BuildEpisodeFileName(
        string showName,
        string episodeCode,
        string extension,
        string? episodeTitle = null,
        NamingProfile? profile = null)
    {
        profile ??= NamingProfile.Default;
        showName = PathSanitizer.SanitizeFileName(showName.Trim());
        var baseName = profile.FormatEpisode(
            showName,
            episodeCode,
            string.IsNullOrWhiteSpace(episodeTitle) ? null : PathSanitizer.SanitizeFileName(episodeTitle.Trim()));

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

    public static string BuildSeasonFolderName(string showName, int seasonNumber, NamingProfile? profile = null)
    {
        profile ??= NamingProfile.Default;
        showName = PathSanitizer.SanitizeFileName(showName.Trim());
        return profile.FormatSeason(showName, seasonNumber);
    }

    public static string SuggestSeasonFolderName(
        string folderName,
        string showName,
        NamingProfile? profile = null,
        IEnumerable<string?>? episodeFileNames = null)
    {
        var seasonNumber = TryParseSeasonNumber(folderName)
            ?? TryInferSeasonNumberFromFileNames(episodeFileNames ?? [])
            ?? 1;
        return BuildSeasonFolderName(showName, seasonNumber, profile);
    }

    public static string NormalizeSeasonFolderName(string folderName, string showName, NamingProfile? profile = null)
    {
        var seasonNumber = TryParseSeasonNumber(folderName);
        if (seasonNumber is not null)
            return BuildSeasonFolderName(showName, seasonNumber.Value, profile);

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
        if (!episodeMatch.Success)
            episodeMatch = FilenameTokenizer.BareEpisodeRegex().Match(fileNameWithoutExtension);

        if (episodeMatch.Success)
        {
            var idx = fileNameWithoutExtension.IndexOf(episodeMatch.Value, StringComparison.OrdinalIgnoreCase);
            if (idx > 0)
            {
                var prefix = fileNameWithoutExtension[..idx].TrimEnd('.', ' ', '-', '_');
                var prefixTokens = FilenameTokenizer.Tokenize(prefix);
                var name = FilenameTokenizer.GetTitleFromTokens(prefixTokens);
                if (!string.IsNullOrWhiteSpace(name))
                    return PathSanitizer.SanitizeFileName(name);
            }
        }

        return InferShowNameFromTokens(tokens);
    }

    public static string? TryInferShowNameFromParentFolder(string seasonFolderPath)
    {
        var parentName = Directory.GetParent(seasonFolderPath)?.Name;
        if (string.IsNullOrWhiteSpace(parentName))
            return null;

        if (TryParseSeasonNumber(parentName) is not null)
            return null;

        var showName = MovieNamingBuilder.StripYearSuffixes(parentName.Trim());
        if (string.IsNullOrWhiteSpace(showName))
            return null;

        if (!showName.Contains(' ') && SmartExcludeRules.ShouldAutoExclude(showName))
            return null;

        return PathSanitizer.SanitizeFileName(showName);
    }

    public static string? TryInferEpisodeTitle(string fileName, IEnumerable<string>? excludedTerms = null)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var tokens = FilenameTokenizer.Tokenize(stem);
        var episodeIndex = tokens.FindIndex(t => t.Kind == TokenKind.Episode);
        if (episodeIndex < 0)
            return null;

        var excluded = excludedTerms?
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var titleParts = new List<string>();
        for (var i = episodeIndex + 1; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (token.Kind == TokenKind.Episode)
                continue;

            if (excluded?.Contains(token.Text) == true)
                continue;

            if (SmartExcludeRules.ShouldAutoExclude(token.Text))
                break;

            if (token.Kind == TokenKind.Title)
                titleParts.Add(token.Text);
        }

        if (titleParts.Count > 0)
        {
            var tokenTitle = string.Join(" ", titleParts);
            var dashTitle = TryInferEpisodeTitleFromDashSuffix(stem, excluded);
            if (dashTitle is not null && dashTitle.Length > tokenTitle.Length)
                return dashTitle;

            return string.IsNullOrWhiteSpace(tokenTitle) ? null : tokenTitle;
        }

        return TryInferEpisodeTitleFromDashSuffix(stem, excluded);
    }

    private static string? TryInferEpisodeTitleFromDashSuffix(string stem, HashSet<string>? excluded)
    {
        var match = FilenameTokenizer.EpisodeRegex().Match(stem);
        if (!match.Success)
            match = FilenameTokenizer.BareEpisodeRegex().Match(stem);
        if (!match.Success)
            return null;

        var afterCode = stem[(match.Index + match.Length)..].TrimStart();
        if (!afterCode.StartsWith('-'))
            return null;

        var title = afterCode.TrimStart('-').Trim();
        if (string.IsNullOrWhiteSpace(title))
            return null;

        var parenIdx = title.IndexOf('(');
        if (parenIdx > 0)
            title = title[..parenIdx].Trim();

        if (excluded is not null)
        {
            var filtered = title
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(word => !excluded.Contains(word))
                .ToList();
            if (filtered.Count == 0)
                return null;

            title = string.Join(" ", filtered);
        }

        return string.IsNullOrWhiteSpace(title) ? null : title;
    }

    [GeneratedRegex(@"^Season\s*(\d{1,2})$", RegexOptions.IgnoreCase)]
    private static partial Regex SeasonFolderRegex();

    [GeneratedRegex(@"^S(\d{1,2})$", RegexOptions.IgnoreCase)]
    private static partial Regex ShortSeasonRegex();

    [GeneratedRegex(@"\bSeason\s*(\d{1,2})\b", RegexOptions.IgnoreCase)]
    private static partial Regex EmbeddedSeasonRegex();

    [GeneratedRegex(@"\bS(\d{1,2})\b(?![Ee]\d)", RegexOptions.IgnoreCase)]
    private static partial Regex EmbeddedShortSeasonRegex();
}
