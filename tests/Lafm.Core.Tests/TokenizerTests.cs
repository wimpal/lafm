using Lafm.Core.Naming;
using Lafm.Core.Parsing;

namespace Lafm.Core.Tests;

public class TokenizerTests
{
    [Fact]
    public void Encino_Man_1992_Tokens_YearAndTitle()
    {
        var tokens = FilenameTokenizer.Tokenize("Encino.Man.1992.1080p.WEBRip.x265-LAMA[TGx]");
        var year = FilenameTokenizer.GetYearFromTokens(tokens);
        Assert.Equal(1992, year);
        var title = FilenameTokenizer.GetTitleFromTokens(tokens);
        Assert.Contains("Encino", title);
        Assert.Contains("Man", title);
        Assert.DoesNotContain("1080p", title);
    }

    [Fact]
    public void Encino_Man_Builds_MovieName()
    {
        var tokens = FilenameTokenizer.Tokenize("Encino.Man.1992.1080p.WEBRip.x265-LAMA[TGx]");
        var result = MovieNamingBuilder.Build(tokens);
        Assert.Equal("Encino Man (1992)", result.BaseName);
        Assert.False(result.MissingYearWarning);
    }

    [Fact]
    public void A_Knights_Tale_Includes_Article_A()
    {
        var tokens = FilenameTokenizer.Tokenize("A.Knight's.Tale.(2001).(1080p BluRay x265 10bit Tigole)");
        var aToken = tokens.First(t => t.Text == "A");
        Assert.False(aToken.IsExcluded);
        Assert.Equal(TokenKind.Title, aToken.Kind);
        var result = MovieNamingBuilder.Build(tokens);
        Assert.Equal("A Knight's Tale (2001)", result.BaseName);
    }

    [Fact]
    public void Iron_Lung_2026_BracketFormat()
    {
        var tokens = FilenameTokenizer.Tokenize("Iron Lung (2026) [1080p] [WEBRip] [5.1] [YTS.BZ]");
        var result = MovieNamingBuilder.Build(tokens);
        Assert.Equal("Iron Lung (2026)", result.BaseName);
    }

    [Fact]
    public void Breakfast_Club_1985_Remastered()
    {
        var tokens = FilenameTokenizer.Tokenize("The.Breakfast.Club.1985.REMASTERED.1080p.BluRay.H264.AAC5.1 [88]");
        var result = MovieNamingBuilder.Build(tokens);
        Assert.Equal("The Breakfast Club (1985)", result.BaseName);
        Assert.DoesNotContain("88", result.BaseName);
    }

    [Fact]
    public void Episode_Code_Parsed_Lowercase()
    {
        var code = TvNamingBuilder.TryParseEpisodeCode("Breaking.Bad.S01E05.1080p.mkv");
        Assert.Equal("s01e05", code);
    }

    [Fact]
    public void Episode_Name_Omits_Empty_Title()
    {
        var name = TvNamingBuilder.BuildEpisodeFileName("Breaking Bad", "s01e05", ".mkv", null);
        Assert.Equal("Breaking Bad - s01e05.mkv", name);
    }

    [Fact]
    public void Episode_Name_Includes_Title_When_Set()
    {
        var name = TvNamingBuilder.BuildEpisodeFileName("Breaking Bad", "s01e05", ".mkv", "Gray Matter");
        Assert.Equal("Breaking Bad - s01e05 - Gray Matter.mkv", name);
    }

    [Fact]
    public void Season_Folder_Normalized_To_Two_Digits()
    {
        Assert.Equal("Season 01", TvNamingBuilder.NormalizeSeasonFolderName("Season 1"));
        Assert.Equal("Season 01", TvNamingBuilder.NormalizeSeasonFolderName("S01"));
    }

    [Fact]
    public void Season_Folder_Suggested_From_Embedded_S03_In_Release_Name()
    {
        var suggested = TvNamingBuilder.SuggestSeasonFolderName(
            "Tom Clancy's Jack Ryan (2018) S03 (1080p BluRay x265 Silence)",
            "Tom Clancy's Jack Ryan (2018)");

        Assert.Equal("Tom Clancy's Jack Ryan (2018) - Season 03", suggested);
    }

    [Fact]
    public void Season_Folder_Suggested_From_Season_Phrase()
    {
        var suggested = TvNamingBuilder.SuggestSeasonFolderName(
            "Lucifer (2016) Season 1-6 S01-S06",
            "Lucifer (2016)");

        Assert.Equal("Lucifer (2016) - Season 01", suggested);
    }

    [Fact]
    public void Season_Folder_Normalized_With_Show_Title()
    {
        var normalized = TvNamingBuilder.NormalizeSeasonFolderName("Season 3", "Breaking Bad");

        Assert.Equal("Breaking Bad - Season 03", normalized);
    }

    [Fact]
    public void Episode_Title_Inferred_From_Dash_Separated_Name()
    {
        var title = TvNamingBuilder.TryInferEpisodeTitle(
            "Tom Clancy's Jack Ryan (2018) - S03E01 - Falcon (1080p BluRay x265 Silence).mkv");

        Assert.Equal("Falcon", title);
    }

    [Fact]
    public void Episode_Title_Inferred_From_Dotted_Name()
    {
        var title = TvNamingBuilder.TryInferEpisodeTitle("Breaking.Bad.S01E05.Gray.Matter.1080p.mkv");

        Assert.Equal("Gray Matter", title);
    }

    [Fact]
    public void Episode_Title_Returns_Null_When_Only_Release_Info_Follows_Code()
    {
        var title = TvNamingBuilder.TryInferEpisodeTitle("Show.Name.S01E05.1080p.WEBRip.mkv");

        Assert.Null(title);
    }

    [Fact]
    public void Episode_Title_Inferred_For_Second_Dash_Separated_Episode()
    {
        var title = TvNamingBuilder.TryInferEpisodeTitle(
            "Tom Clancy's Jack Ryan (2018) - S03E02 - Old Haunts (1080p BluRay x265 Silence).mkv");

        Assert.Equal("Old Haunts", title);
    }
}
