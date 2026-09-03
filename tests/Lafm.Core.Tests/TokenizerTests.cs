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
    public void Bare_Episode_Code_Parsed_As_Season_01()
    {
        var code = TvNamingBuilder.TryParseEpisodeCode("The Vietnam War 2017 E01 Deja Vu.mkv");
        Assert.Equal("s01e01", code);
    }

    [Fact]
    public void Bare_Episode_Token_Recognized()
    {
        var tokens = FilenameTokenizer.Tokenize("The Vietnam War 2017 E01 Deja Vu");
        Assert.Contains(tokens, t => t.Text == "E01" && t.Kind == TokenKind.Episode);
    }

    [Fact]
    public void Full_Season_Episode_Preferred_Over_Bare_Match()
    {
        var code = TvNamingBuilder.TryParseEpisodeCode("Show.S02E03.mkv");
        Assert.Equal("s02e03", code);
    }

    [Fact]
    public void Episode_Code_Uses_Folder_Season_When_File_Has_Wrong_Season()
    {
        var code = TvNamingBuilder.TryParseEpisodeCode("Billions - s01e01 - Chucky Rhoades's Greatest Game.mp4", 4);
        Assert.Equal("s04e01", code);
    }

    [Fact]
    public void Bare_Episode_Code_Uses_Folder_Season()
    {
        var code = TvNamingBuilder.TryParseEpisodeCode("The Vietnam War 2017 E05 Deja Vu.mkv", 3);
        Assert.Equal("s03e05", code);
    }

    [Fact]
    public void Episode_Code_Keeps_File_Season_When_Folder_Season_Unknown()
    {
        Assert.Equal("s02e03", TvNamingBuilder.TryParseEpisodeCode("Show.S02E03.mkv", null));
        Assert.Equal("s01e01", TvNamingBuilder.TryParseEpisodeCode("The Vietnam War 2017 E01 Deja Vu.mkv", null));
    }

    [Fact]
    public void Season_Number_Parsed_From_Show_Prefixed_Folder_Name()
    {
        Assert.Equal(4, TvNamingBuilder.TryParseSeasonNumber("Billions - Season 04"));
    }

    [Fact]
    public void Episode_Code_For_Folder_Overrides_Wrong_File_Season()
    {
        var code = TvNamingBuilder.TryParseEpisodeCodeForFolder(
            "Billions - s01e12 - Extreme Sandbox.mp4",
            "Billions - Season 04");

        Assert.Equal("s04e12", code);
    }

    [Fact]
    public void Episode_Code_For_Folder_Uses_Path_When_Display_Name_Has_No_Season()
    {
        var code = TvNamingBuilder.TryParseEpisodeCodeForFolder(
            "Billions - s01e01.mp4",
            "Billions",
            @"D:\Series\Billions\Season 04");

        Assert.Equal("s04e01", code);
    }

    [Fact]
    public void Episode_Code_For_Folder_Keeps_File_Season_When_Folder_Has_No_Season()
    {
        var code = TvNamingBuilder.TryParseEpisodeCodeForFolder("Show.S02E03.mkv", "Show extras");
        Assert.Equal("s02e03", code);
    }

    [Fact]
    public void Episode_Code_For_Folder_Null_When_File_Has_No_Episode_Marker()
    {
        Assert.Null(TvNamingBuilder.TryParseEpisodeCodeForFolder("Billions.mp4", "Billions - Season 04"));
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
    public void Season_Folder_Suggested_From_Episode_File_Names_When_Folder_Has_No_Season()
    {
        var suggested = TvNamingBuilder.SuggestSeasonFolderName(
            "Top Gear",
            "Top Gear",
            episodeFileNames:
            [
                "Top Gear S15E01 - Icelandic Volcano.mp4",
                "Top Gear S15E02 - Cheap Sports Saloons.mp4"
            ]);

        Assert.Equal("Top Gear - Season 15", suggested);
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
    public void Episode_Title_Ignores_Internal_Release_Tag()
    {
        var title = TvNamingBuilder.TryInferEpisodeTitle("The.Witcher.US.S01E01.INTERNAL.1080p.mkv");

        Assert.Null(title);
    }

    [Fact]
    public void Episode_Title_Inferred_From_Dash_Separated_All_Caps_Words()
    {
        var title = TvNamingBuilder.TryInferEpisodeTitle(
            "Orange Is the New Black - s01e06 - WAC Pack.mkv");

        Assert.Equal("WAC Pack", title);
    }

    [Fact]
    public void Episode_Title_Respects_Excluded_Reference_Terms()
    {
        var title = TvNamingBuilder.TryInferEpisodeTitle(
            "The.Witcher.US.S01E01.INTERNAL.Gray.Matter.1080p.mkv",
            ["INTERNAL"]);

        Assert.Equal("Gray Matter", title);
    }

    [Fact]
    public void Part_II_And_III_Preserved_In_Movie_Title()
    {
        var partTwo = FilenameTokenizer.Tokenize(
            "Back To The Future Part II 1989 Remastered 1080p BluRay HEVC x265 5.1 BONE");
        var partTwoResult = MovieNamingBuilder.Build(partTwo);
        Assert.Equal("Back To The Future Part II (1989)", partTwoResult.BaseName);
        Assert.False(partTwo.First(t => t.Text == "II").IsExcluded);

        var partThree = FilenameTokenizer.Tokenize(
            "Back To The Future Part III 1990 Remastered 1080p BluRay HEVC x265 5.1 BONE");
        var partThreeResult = MovieNamingBuilder.Build(partThree);
        Assert.Equal("Back To The Future Part III (1990)", partThreeResult.BaseName);
        Assert.False(partThree.First(t => t.Text == "III").IsExcluded);
    }

    [Fact]
    public void Sequel_number_and_year_split_when_dot_separated()
    {
        var tokens = FilenameTokenizer.Tokenize("Scary.Movie.5.2013.720p.BluRay.x264.700MB-Mkvking");
        Assert.Contains(tokens, t => t.Text == "5" && t.Kind == TokenKind.Title);
        Assert.Contains(tokens, t => t.Text == "2013" && t.Kind == TokenKind.Year);
        Assert.Equal(2013, FilenameTokenizer.GetYearFromTokens(tokens));

        var title = FilenameTokenizer.GetTitleFromTokens(tokens);
        Assert.Contains("Scary", title);
        Assert.Contains("Movie", title);
        Assert.Contains("5", title);
        Assert.DoesNotContain("2013", title);
        Assert.DoesNotContain("5.2013", title);
    }

    [Fact]
    public void Audio_channel_notation_stays_together()
    {
        var tokens = FilenameTokenizer.Tokenize("The.Breakfast.Club.1985.REMASTERED.1080p.BluRay.H264.AAC5.1");
        Assert.Contains(tokens, t => t.Text == "AAC5.1");
    }

    [Fact]
    public void Roman_numerals_are_not_treated_as_release_groups()
    {
        Assert.True(SmartExcludeRules.IsRomanNumeral("II"));
        Assert.True(SmartExcludeRules.IsRomanNumeral("III"));
        Assert.True(SmartExcludeRules.IsRomanNumeral("IV"));
        Assert.False(SmartExcludeRules.IsRomanNumeral("BONE"));
        Assert.False(SmartExcludeRules.IsRomanNumeral("HEVC"));
    }

    [Fact]
    public void Episode_Title_Inferred_From_Space_Separated_Name()
    {
        var title = TvNamingBuilder.TryInferEpisodeTitle(
            "The IT Crowd S01E01 Yesterdays Jam DVDRip BONE.mp4");

        Assert.Equal("Yesterdays Jam", title);
    }

    [Fact]
    public void Episode_Title_Respects_Excluded_Terms_In_Space_Separated_Name()
    {
        var title = TvNamingBuilder.TryInferEpisodeTitle(
            "The IT Crowd S01E02 Calamity Jen DVDRip BONE.mp4",
            ["Jen"]);

        Assert.Equal("Calamity", title);
    }

    [Fact]
    public void Episode_Title_Inferred_For_Second_Dash_Separated_Episode()
    {
        var title = TvNamingBuilder.TryInferEpisodeTitle(
            "Tom Clancy's Jack Ryan (2018) - S03E02 - Old Haunts (1080p BluRay x265 Silence).mkv");

        Assert.Equal("Old Haunts", title);
    }

    [Fact]
    public void Episode_Title_Keeps_Uppercase_Words_In_Dash_Separated_Title()
    {
        var title = TvNamingBuilder.TryInferEpisodeTitle(
            "Top Gear S19E02 - Western USA Road Trip.mp4");

        Assert.Equal("Western USA Road Trip", title);
    }

    [Fact]
    public void Underscore_Separated_Episode_File_Tokens_Show_And_Episode()
    {
        var stem = "The_Mentalist_S01E01_x265_720p_BluRay_30NAMA";
        var tokens = FilenameTokenizer.Tokenize(stem);

        Assert.Contains(tokens, t => t.Text == "The" && t.Kind == TokenKind.Title && !t.IsExcluded);
        Assert.Contains(tokens, t => t.Text == "Mentalist" && t.Kind == TokenKind.Title && !t.IsExcluded);
        Assert.Contains(tokens, t => t.Text == "S01E01" && t.Kind == TokenKind.Episode);
        Assert.Contains(tokens, t => t.Text == "720p" && t.IsExcluded);

        Assert.Equal("The Mentalist", TvNamingBuilder.InferShowNameFromFileName(stem));
        Assert.Equal("s01e01", TvNamingBuilder.TryParseEpisodeCode(stem + ".mkv"));
    }

    [Fact]
    public void Show_Name_Falls_Back_To_Parent_Folder()
    {
        var showName = TvNamingBuilder.TryInferShowNameFromParentFolder(@"D:\Series\The Mentalist (2008)\s01");
        Assert.Equal("The Mentalist", showName);
    }

    [Fact]
    public void Show_Name_Parent_Fallback_Skips_Generic_Quality_Folders()
    {
        var showName = TvNamingBuilder.TryInferShowNameFromParentFolder(@"D:\Series\720p\s01");
        Assert.Null(showName);
    }
}
