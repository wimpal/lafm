namespace Lafm.Core.Subtitles;

public static class SubtitleSidecarPathBuilder
{
    public static string Build(string videoPath, string languageCode)
    {
        var folder = Path.GetDirectoryName(videoPath)
            ?? throw new InvalidOperationException("Video path has no directory.");
        var stem = Path.GetFileNameWithoutExtension(videoPath);
        var lang = NormalizeLanguageCode(languageCode);
        var fileName = string.IsNullOrWhiteSpace(lang)
            ? $"{stem}.srt"
            : $"{stem}.{lang}.srt";

        return Path.Combine(folder, fileName);
    }

    public static string NormalizeLanguageCode(string languageCode) =>
        languageCode.Trim().ToLowerInvariant();
}
