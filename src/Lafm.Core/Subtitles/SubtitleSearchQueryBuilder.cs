using Lafm.Core.Naming;
using Lafm.Core.Parsing;

namespace Lafm.Core.Subtitles;

public static class SubtitleSearchQueryBuilder
{
    public static SubtitleSearchContext FromMovie(string videoPath, IEnumerable<Token> tokens, int? yearOverride)
    {
        var year = yearOverride ?? FilenameTokenizer.GetYearFromTokens(tokens);
        var title = FilenameTokenizer.GetTitleFromTokens(tokens);
        if (string.IsNullOrWhiteSpace(title))
            title = Path.GetFileNameWithoutExtension(videoPath);

        return new SubtitleSearchContext
        {
            VideoPath = videoPath,
            MovieTitle = title.Trim(),
            MovieYear = year
        };
    }

    public static SubtitleSearchContext FromEpisode(
        string videoPath,
        string showName,
        int? folderSeasonNumber = null)
    {
        var fileName = Path.GetFileName(videoPath);
        var parentName = Path.GetFileName(Path.GetDirectoryName(videoPath) ?? string.Empty);
        var season = folderSeasonNumber
            ?? TvNamingBuilder.TryParseSeasonNumber(parentName)
            ?? TvNamingBuilder.TryParseSeasonFromFileName(fileName);
        var episode = TvNamingBuilder.TryParseEpisodeNumber(fileName);

        return new SubtitleSearchContext
        {
            VideoPath = videoPath,
            ShowName = string.IsNullOrWhiteSpace(showName) ? null : showName.Trim(),
            SeasonNumber = season,
            EpisodeNumber = episode
        };
    }
}
