namespace Lafm.Core.Naming;

public sealed class NamingProfile
{
    public string Id { get; set; } = "default";
    public string Name { get; set; } = "Default";
    public string MovieFormatWithYear { get; set; } = "{Title} ({Year})";
    public string MovieFormatWithoutYear { get; set; } = "{Title}";
    public string EpisodeFormatWithoutTitle { get; set; } = "{Show} - {EpisodeCode}";
    public string EpisodeFormatWithTitle { get; set; } = "{Show} - {EpisodeCode} - {EpisodeTitle}";
    public string SeasonFolderFormat { get; set; } = "{Show} - Season {Season:00}";

    public static NamingProfile Default => new();

    public string FormatMovie(string title, int? year)
    {
        var template = year is null ? MovieFormatWithoutYear : MovieFormatWithYear;
        return Apply(template, new Dictionary<string, string>
        {
            ["Title"] = title,
            ["Year"] = year?.ToString() ?? string.Empty
        });
    }

    public string FormatEpisode(string showName, string episodeCode, string? episodeTitle)
    {
        var template = string.IsNullOrWhiteSpace(episodeTitle)
            ? EpisodeFormatWithoutTitle
            : EpisodeFormatWithTitle;
        return Apply(template, new Dictionary<string, string>
        {
            ["Show"] = showName,
            ["EpisodeCode"] = episodeCode,
            ["EpisodeTitle"] = episodeTitle ?? string.Empty
        });
    }

    public string FormatSeason(string showName, int seasonNumber) =>
        Apply(SeasonFolderFormat, new Dictionary<string, string>
        {
            ["Show"] = showName,
            ["Season"] = seasonNumber.ToString(),
            ["Season:00"] = seasonNumber.ToString("D2")
        });

    private static string Apply(string template, IReadOnlyDictionary<string, string> values)
    {
        var result = template;
        foreach (var (key, value) in values)
            result = result.Replace("{" + key + "}", value, StringComparison.OrdinalIgnoreCase);

        return PathSanitizer.SanitizeFileName(result.Trim());
    }
}
