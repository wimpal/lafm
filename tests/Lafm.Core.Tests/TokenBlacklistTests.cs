using Lafm.Core.Parsing;

namespace Lafm.Core.Tests;

public class TokenBlacklistTests
{
    [Fact]
    public void Apply_Excludes_Blacklisted_Tokens()
    {
        var tokens = FilenameTokenizer.Tokenize("Oppenheimer.10bit.2160p.2023");
        TokenBlacklist.Apply(tokens, ["10bit", "2160p"]);

        var tenBit = tokens.First(t => t.Text == "10bit");
        Assert.True(tenBit.IsExcluded);
    }

    [Fact]
    public void ContainsEntry_Is_Case_Insensitive()
    {
        Assert.True(TokenBlacklist.ContainsEntry(["10bit"], "10BIT"));
    }
}
