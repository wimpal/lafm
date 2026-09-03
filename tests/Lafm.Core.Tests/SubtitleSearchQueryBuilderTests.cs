using Lafm.Core.Naming;
using Lafm.Core.Parsing;
using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class SubtitleSearchQueryBuilderTests
{
    [Fact]
    public void FromMovie_uses_title_and_year()
    {
        var tokens = FilenameTokenizer.Tokenize("The Breakfast Club 1985 1080p");
        var context = SubtitleSearchQueryBuilder.FromMovie(@"C:\Movies\The Breakfast Club (1985)\movie.mkv", tokens, null);

        Assert.Equal("The Breakfast Club", context.MovieTitle);
        Assert.Equal(1985, context.MovieYear);
    }

    [Fact]
    public void FromEpisode_parses_show_and_episode_numbers()
    {
        var context = SubtitleSearchQueryBuilder.FromEpisode(
            @"C:\Series\The Witcher\Season 01\The Witcher - s01e03.mkv",
            "The Witcher");

        Assert.Equal("The Witcher", context.ShowName);
        Assert.Equal(1, context.SeasonNumber);
        Assert.Equal(3, context.EpisodeNumber);
    }

    [Fact]
    public void FromEpisode_uses_parent_folder_season_when_file_has_wrong_season()
    {
        var context = SubtitleSearchQueryBuilder.FromEpisode(
            @"C:\Series\Billions\Billions - Season 04\Billions - s01e01.mkv",
            "Billions");

        Assert.Equal(4, context.SeasonNumber);
        Assert.Equal(1, context.EpisodeNumber);
    }

    [Fact]
    public void FromEpisode_parses_bare_episode_and_explicit_folder_season()
    {
        var context = SubtitleSearchQueryBuilder.FromEpisode(
            @"C:\Series\The Vietnam War\Season 02\The Vietnam War 2017 E05 Deja Vu.mkv",
            "The Vietnam War",
            folderSeasonNumber: 2);

        Assert.Equal(2, context.SeasonNumber);
        Assert.Equal(5, context.EpisodeNumber);
    }
}
