namespace Lafm.Core.Subtitles;

public static class SubtitleLanguageHelper
{
    private static readonly Dictionary<string, string> ToBcp47 = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = "en-US", ["eng"] = "en-US",
        ["nl"] = "nl-NL", ["nld"] = "nl-NL", ["dut"] = "nl-NL",
        ["de"] = "de-DE", ["deu"] = "de-DE", ["ger"] = "de-DE",
        ["fr"] = "fr-FR", ["fre"] = "fr-FR", ["fra"] = "fr-FR",
        ["es"] = "es-ES", ["spa"] = "es-ES",
        ["it"] = "it-IT", ["ita"] = "it-IT",
        ["pt"] = "pt-PT", ["por"] = "pt-PT",
        ["sv"] = "sv-SE", ["swe"] = "sv-SE",
        ["no"] = "nb-NO", ["nor"] = "nb-NO",
        ["da"] = "da-DK", ["dan"] = "da-DK",
        ["fi"] = "fi-FI", ["fin"] = "fi-FI",
        ["pl"] = "pl-PL", ["pol"] = "pl-PL",
        ["ru"] = "ru-RU", ["rus"] = "ru-RU",
        ["ja"] = "ja-JP", ["jpn"] = "ja-JP",
        ["zh"] = "zh-CN", ["chi"] = "zh-CN", ["zho"] = "zh-CN",
        ["ko"] = "ko-KR", ["kor"] = "ko-KR",
    };

    public static string? TryGetLanguageFromSrtPath(string srtPath)
    {
        var stem = Path.GetFileNameWithoutExtension(srtPath);
        var dot = stem.LastIndexOf('.');
        if (dot < 0)
            return null;

        var suffix = stem[(dot + 1)..];
        if (ToBcp47.TryGetValue(suffix, out var bcp47))
            return bcp47;

        if (suffix.Contains('-'))
        {
            var parts = suffix.Split('-');
            if (parts.Length == 2 && parts[0].Length is 2 or 3 && parts[1].Length is 2)
                return $"{parts[0].ToLowerInvariant()}-{parts[1].ToUpperInvariant()}";
        }

        return null;
    }

    public static IReadOnlyList<string> GetAvailableLanguages() =>
        ["en-US", "nl-NL", "de-DE", "fr-FR", "es-ES", "it-IT", "pt-PT",
         "sv-SE", "nb-NO", "da-DK", "fi-FI", "pl-PL", "ru-RU"];
}
