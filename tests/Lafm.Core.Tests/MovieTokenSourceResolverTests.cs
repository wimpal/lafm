using Lafm.Core.Naming;
using Lafm.Core.Parsing;

namespace Lafm.Core.Tests;

public class MovieTokenSourceResolverTests
{
    [Fact]
    public void Prefers_spaced_folder_name_over_dotless_release_video_stem()
    {
        var folder = @"D:\Movies\Dreamworks Animation\How to Train Your Dragon (2010) IMDB 8.1";
        var video = @"D:\Movies\Dreamworks Animation\How to Train Your Dragon (2010) IMDB 8.1\cbgb.howtotrainyourdragon1080.mkv";

        var stem = MovieTokenSourceResolver.Resolve(folder, video);

        Assert.Equal("How to Train Your Dragon (2010) IMDB 8.1", stem);
    }

    [Fact]
    public void Keeps_video_stem_when_folder_and_video_use_same_dotted_release_name()
    {
        var folder = @"D:\Movies\Encino.Man.1992";
        var video = @"D:\Movies\Encino.Man.1992\Encino.Man.1992.1080p.mkv";

        var stem = MovieTokenSourceResolver.Resolve(folder, video);

        Assert.Equal("Encino.Man.1992.1080p", stem);
    }

    [Fact]
    public void Prefers_spaced_folder_name_when_video_is_dotted_release_name()
    {
        var folder = @"D:\Movies\The Breakfast Club (1985)";
        var video = @"D:\Movies\The Breakfast Club (1985)\The.Breakfast.Club.1985.1080p.mkv";

        var stem = MovieTokenSourceResolver.Resolve(folder, video);

        Assert.Equal("The Breakfast Club (1985)", stem);
    }

    [Fact]
    public void Build_from_folder_prefers_proper_title_over_release_filename()
    {
        var folder = @"D:\Movies\How to Train Your Dragon (2010) IMDB 8.1";
        var video = @"D:\Movies\How to Train Your Dragon (2010) IMDB 8.1\cbgb.howtotrainyourdragon1080.mkv";
        var stem = MovieTokenSourceResolver.Resolve(folder, video);
        var tokens = FilenameTokenizer.Tokenize(stem);
        var result = MovieNamingBuilder.Build(tokens);

        Assert.Equal("How to Train Your Dragon (2010)", result.BaseName);
        Assert.False(result.MissingYearWarning);
    }
}
