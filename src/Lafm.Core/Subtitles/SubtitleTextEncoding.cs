using System.Text;

namespace Lafm.Core.Subtitles;

public static class SubtitleTextEncoding
{
    private static bool _registered;

    public static string Decode(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

        if (IsValidUtf8(bytes))
            return Encoding.UTF8.GetString(bytes);

        EnsureCodePagesRegistered();
        return Encoding.GetEncoding(1252).GetString(bytes);
    }

    private static void EnsureCodePagesRegistered()
    {
        if (_registered)
            return;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        _registered = true;
    }

    private static bool IsValidUtf8(byte[] bytes)
    {
        var i = 0;
        while (i < bytes.Length)
        {
            var b = bytes[i];
            int continuationCount;

            if (b <= 0x7F)
            {
                i++;
                continue;
            }
            else if ((b & 0xE0) == 0xC0)
                continuationCount = 1;
            else if ((b & 0xF0) == 0xE0)
                continuationCount = 2;
            else if ((b & 0xF8) == 0xF0)
                continuationCount = 3;
            else
                return false;

            if (i + continuationCount >= bytes.Length)
                return false;

            for (var j = 1; j <= continuationCount; j++)
            {
                if ((bytes[i + j] & 0xC0) != 0x80)
                    return false;
            }

            i += 1 + continuationCount;
        }

        return true;
    }
}
