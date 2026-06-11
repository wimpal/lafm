namespace Lafm.Core.Parsing;

public sealed class Token
{
    public string Text { get; }
    public bool IsExcluded { get; set; }
    public TokenKind Kind { get; set; }

    public Token(string text, bool isExcluded, TokenKind kind)
    {
        Text = text;
        IsExcluded = isExcluded;
        Kind = kind;
    }

    public Token Clone() => new(Text, IsExcluded, Kind);
}
