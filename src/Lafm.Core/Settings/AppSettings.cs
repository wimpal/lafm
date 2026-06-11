namespace Lafm.Core.Settings;

public sealed class AppSettings
{
    public string PcMoviesPath { get; set; } = string.Empty;
    public string PcSeriesPath { get; set; } = string.Empty;
    public string NasMoviesPath { get; set; } = string.Empty;
    public string NasShowsPath { get; set; } = string.Empty;
    public List<string> SidecarExtensions { get; set; } = [".srt", ".vtt", ".nfo"];
    public List<string> VideoExtensions { get; set; } = [".mkv", ".mp4", ".avi", ".m4v"];
    public List<string> TokenBlacklist { get; set; } = [];

    public static AppSettings CreateDefault() => new();
}
