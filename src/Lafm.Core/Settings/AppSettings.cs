namespace Lafm.Core.Settings;

using Lafm.Core.Naming;

public sealed class AppSettings
{
    public string PcMoviesPath { get; set; } = string.Empty;
    public string PcDocumentariesPath { get; set; } = string.Empty;
    public string PcSeriesPath { get; set; } = string.Empty;
    public string NasMoviesPath { get; set; } = string.Empty;
    public string NasDocumentariesPath { get; set; } = string.Empty;
    public string NasShowsPath { get; set; } = string.Empty;
    public List<string> SidecarExtensions { get; set; } = [".srt", ".vtt", ".nfo"];
    public List<string> VideoExtensions { get; set; } = [".mkv", ".mp4", ".avi", ".m4v"];
    public List<string> TokenBlacklist { get; set; } = [];
    public string OpenSubtitlesApiKey { get; set; } = string.Empty;
    public List<string> SubtitleLanguages { get; set; } = ["en"];
    public bool SubtitleIncludeMachineTranslated { get; set; }
    public int SubtitleDurationWarnMinutes { get; set; } = 3;
    public List<string> SubtitleMissingIgnorePaths { get; set; } = [];
    public string ActiveNamingProfileId { get; set; } = "default";
    public List<NamingProfile> NamingProfiles { get; set; } = [NamingProfile.Default];

    public NamingProfile ActiveNamingProfile =>
        NamingProfiles.FirstOrDefault(p => string.Equals(p.Id, ActiveNamingProfileId, StringComparison.OrdinalIgnoreCase))
        ?? NamingProfile.Default;

    public static AppSettings CreateDefault() => new();
}
