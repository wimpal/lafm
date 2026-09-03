using System.Text;
using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class SubtitleTextEncodingTests
{
    [Fact]
    public void Decode_utf8_without_bom()
    {
        var bytes = Encoding.UTF8.GetBytes("Hello café");
        var text = SubtitleTextEncoding.Decode(bytes);
        Assert.Equal("Hello café", text);
    }

    [Fact]
    public void Decode_utf8_with_bom()
    {
        var content = Encoding.UTF8.GetBytes("Hello");
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(content).ToArray();
        var text = SubtitleTextEncoding.Decode(bytes);
        Assert.Equal("Hello", text);
    }

    [Fact]
    public void Decode_utf16_le_with_bom()
    {
        var content = Encoding.Unicode.GetBytes("Hello");
        var bytes = new byte[] { 0xFF, 0xFE }.Concat(content).ToArray();
        var text = SubtitleTextEncoding.Decode(bytes);
        Assert.Equal("Hello", text);
    }

    [Fact]
    public void Decode_windows1252_fallback()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var cp1252 = Encoding.GetEncoding(1252);
        var bytes = cp1252.GetBytes("café résumé");
        var text = SubtitleTextEncoding.Decode(bytes);
        Assert.Equal("café résumé", text);
    }
}
