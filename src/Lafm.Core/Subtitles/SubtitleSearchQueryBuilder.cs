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

    public static SubtitleSearchContext FromEpisode(string videoPath, string showName)
    {
        var fileName = Path.GetFileName(videoPath);
        var code = TvNamingBuilder.TryParseEpisodeCode(fileName);
        int? season = null;
        int? episode = null;
        if (code is not null)
        {
            var match = FilenameTokenizer.EpisodeRegex().Match(Path.GetFileNameWithoutExtension(fileName));
            if (match.Success)
            {
                season = int.Parse(match.Groups[1].Value);
                episode = int.Parse(match.Groups[2].Value);
            }
        }

        return new SubtitleSearchContext
        {
            VideoPath = videoPath,
            ShowName = string.IsNullOrWhiteSpace(showName) ? null : showName.Trim(),
            SeasonNumber = season,
            EpisodeNumber = episode
        };
    }
}
