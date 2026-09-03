using System.Security.Cryptography;
using System.Text;
using Lafm.Core.Settings;

namespace Lafm.Core.Subtitles;

public static class SubtitleSpellIgnoreService
{
    private static readonly string SpellIgnoreDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Lafm",
        "spell-ignore");

    public static IReadOnlyList<string> GetGlobalWords(AppSettings settings) =>
        settings.SubtitleSpellIgnoreGlobal.AsReadOnly();

    public static bool AddGlobalWord(string word, AppSettings settings)
    {
        var trimmed = word.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return false;

        if (settings.SubtitleSpellIgnoreGlobal.Any(w => string.Equals(w, trimmed, StringComparison.OrdinalIgnoreCase)))
            return false;

        settings.SubtitleSpellIgnoreGlobal.Add(trimmed);
        return true;
    }

    public static IReadOnlyList<string> GetWords(string videoPath, AppSettings settings)
    {
        var key = NormalizeKey(videoPath);
        return settings.SubtitleSpellIgnoreWords.TryGetValue(key, out var words)
            ? words.AsReadOnly()
            : [];
    }

    public static bool AddWord(string videoPath, string word, AppSettings settings)
    {
        var trimmed = word.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return false;

        var key = NormalizeKey(videoPath);
        if (!settings.SubtitleSpellIgnoreWords.TryGetValue(key, out var words))
        {
            words = [];
            settings.SubtitleSpellIgnoreWords[key] = words;
        }

        if (words.Any(w => string.Equals(w, trimmed, StringComparison.OrdinalIgnoreCase)))
            return false;

        words.Add(trimmed);
        return true;
    }

    /// <summary>
    /// Writes a .lex file that WPF SpellCheck.CustomDictionaries can consume.
    /// Returns the full path of the written file.
    /// </summary>
    public static string WriteLexFile(string videoPath, AppSettings settings)
    {
        var perVideo = GetWords(videoPath, settings);
        var global = GetGlobalWords(settings);
        var merged = global.Concat(perVideo)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var lexPath = GetLexFilePath(videoPath);
        var dir = Path.GetDirectoryName(lexPath)!;
        Directory.CreateDirectory(dir);

        File.WriteAllLines(lexPath, merged, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return lexPath;
    }

    public static string GetLexFilePath(string videoPath)
    {
        var key = NormalizeKey(videoPath);
        var hash = ComputeStableHash(key);
        return Path.Combine(SpellIgnoreDir, hash + ".lex");
    }

    private static string NormalizeKey(string videoPath) =>
        videoPath.Replace('/', '\\').TrimEnd('\\');

    private static string ComputeStableHash(string input)
    {
        var bytes = Encoding.UTF8.GetBytes(input.ToLowerInvariant());
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash)[..16].ToLowerInvariant();
    }
}
