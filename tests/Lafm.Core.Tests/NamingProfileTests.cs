using Lafm.Core.Naming;
using Lafm.Core.Parsing;

namespace Lafm.Core.Tests;

public class NamingProfileTests
{
    [Fact]
    public void Default_movie_format_matches_existing_convention()
    {
        var profile = NamingProfile.Default;
        Assert.Equal("Alien (1979)", profile.FormatMovie("Alien", 1979));
    }

    [Fact]
    public void Episode_format_supports_episode_title()
    {
        var profile = NamingProfile.Default;
        Assert.Equal(
            "Show - s01e02 - Pilot",
            profile.FormatEpisode("Show", "s01e02", "Pilot"));
    }

    [Fact]
    public void Custom_season_format_is_applied()
    {
        var profile = new NamingProfile { SeasonFolderFormat = "Season {Season:00}" };
        Assert.Equal("Season 04", profile.FormatSeason("Ignored", 4));
    }

    [Fact]
    public void Custom_movie_without_year_format_is_applied()
    {
        var profile = new NamingProfile
        {
            MovieFormatWithoutYear = "{Title} - Remastered"
        };
        Assert.Equal("Alien - Remastered", profile.FormatMovie("Alien", null));
    }

    [Fact]
    public void ApplyYearOverride_adds_year_to_manual_title()
    {
        Assert.Equal(
            "Kingsman The Golden Circle (2017)",
            MovieNamingBuilder.ApplyYearOverride("Kingsman The Golden Circle", 2017));
    }

    [Fact]
    public void ApplyYearOverride_replaces_existing_year_on_manual_title()
    {
        Assert.Equal(
            "Kingsman The Golden Circle (2017)",
            MovieNamingBuilder.ApplyYearOverride("Kingsman The Golden Circle (2015)", 2017));
    }

    [Fact]
    public void ApplyYearOverride_removes_year_when_cleared()
    {
        Assert.Equal(
            "Kingsman The Golden Circle",
            MovieNamingBuilder.ApplyYearOverride("Kingsman The Golden Circle (2017)", null));
    }

    [Fact]
    public void TryParseYearInput_requires_four_digits()
    {
        Assert.False(MovieNamingBuilder.TryParseYearInput("2", out _));
        Assert.False(MovieNamingBuilder.TryParseYearInput("201", out _));
        Assert.True(MovieNamingBuilder.TryParseYearInput("2016", out var year));
        Assert.Equal(2016, year);
        Assert.True(MovieNamingBuilder.TryParseYearInput("", out var empty));
        Assert.Null(empty);
    }

    [Fact]
    public void StripYearSuffixes_removes_accumulated_partial_year_suffixes()
    {
        Assert.Equal(
            "Kung Fu Panda 3",
            MovieNamingBuilder.StripYearSuffixes("Kung Fu Panda 3 (2) (20) (201) (2016)"));
    }

    [Fact]
    public void Build_capitalizes_first_letter_of_suggested_name()
    {
        var tokens = FilenameTokenizer.Tokenize("kingsman.the.golden.circle.2017.720p");
        var result = MovieNamingBuilder.Build(tokens, 2017);
        Assert.Equal("Kingsman the golden circle (2017)", result.BaseName);
    }

    [Fact]
    public void CapitalizeFirstLetter_skips_leading_non_letters()
    {
        Assert.Equal("(2017) Movie", PathSanitizer.CapitalizeFirstLetter("(2017) movie"));
    }
}
