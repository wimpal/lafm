namespace Lafm.Core.Settings;

public enum SettingsValidationSeverity
{
    Ok,
    Warning,
    Error
}

public sealed record SettingsValidationItem(
    string Name,
    SettingsValidationSeverity Severity,
    string Message);

public sealed class SettingsValidationService
{
    public IReadOnlyList<SettingsValidationItem> Validate(AppSettings settings)
    {
        var items = new List<SettingsValidationItem>
        {
            ValidateReadableDirectory("PC Movies", settings.PcMoviesPath),
            ValidateReadableDirectory("PC Documentaries", settings.PcDocumentariesPath),
            ValidateReadableDirectory("PC Series", settings.PcSeriesPath),
            ValidateReadableDirectory("PC Books", settings.PcBooksPath),
            ValidateWritableDirectory("NAS Movies", settings.NasMoviesPath),
            ValidateWritableDirectory("NAS Documentaries", settings.NasDocumentariesPath),
            ValidateWritableDirectory("NAS Shows", settings.NasShowsPath),
            ValidateWritableDirectory("NAS Books", settings.NasBooksPath),
            ValidateExtensions("Video extensions", settings.VideoExtensions),
            ValidateExtensions("Sidecar extensions", settings.SidecarExtensions),
            ValidateRobocopy(),
            ValidateFfprobe(),
            ValidateFfmpeg(),
            ValidateOpenSubtitles(settings)
        };

        return items;
    }

    private static SettingsValidationItem ValidateReadableDirectory(string label, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return new(label, SettingsValidationSeverity.Warning, "Path is empty.");

        if (!Directory.Exists(path))
            return new(label, SettingsValidationSeverity.Error, $"Path does not exist: {path}");

        try
        {
            _ = Directory.EnumerateFileSystemEntries(path).Take(1).ToList();
            return new(label, SettingsValidationSeverity.Ok, "Readable.");
        }
        catch (Exception ex)
        {
            return new(label, SettingsValidationSeverity.Error, ex.Message);
        }
    }

    private static SettingsValidationItem ValidateWritableDirectory(string label, string path)
    {
        var readable = ValidateReadableDirectory(label, path);
        if (readable.Severity != SettingsValidationSeverity.Ok)
            return readable;

        try
        {
            var test = Path.Combine(path, $".lafm-write-test-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(test, "test");
            File.Delete(test);
            return new(label, SettingsValidationSeverity.Ok, "Readable and writable.");
        }
        catch (Exception ex)
        {
            return new(label, SettingsValidationSeverity.Error, $"Not writable: {ex.Message}");
        }
    }

    private static SettingsValidationItem ValidateExtensions(string label, IReadOnlyList<string> extensions)
    {
        if (extensions.Count == 0)
            return new(label, SettingsValidationSeverity.Warning, "No extensions configured.");

        var invalid = extensions.Where(e => string.IsNullOrWhiteSpace(e) || !e.StartsWith('.')).ToList();
        return invalid.Count == 0
            ? new(label, SettingsValidationSeverity.Ok, $"{extensions.Count} configured.")
            : new(label, SettingsValidationSeverity.Error, "Extensions must start with a dot.");
    }

    private static SettingsValidationItem ValidateRobocopy()
    {
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        var exists = paths.Any(p => File.Exists(Path.Combine(p, "robocopy.exe")));
        return exists
            ? new("robocopy", SettingsValidationSeverity.Ok, "Available.")
            : new("robocopy", SettingsValidationSeverity.Error, "robocopy.exe was not found on PATH.");
    }

    private static SettingsValidationItem ValidateFfprobe()
    {
        return Media.SubtitleDetector.IsFfprobeAvailable()
            ? new("ffprobe", SettingsValidationSeverity.Ok, "Available for embedded subtitle detection.")
            : new("ffprobe", SettingsValidationSeverity.Warning,
                "ffprobe.exe was not found on PATH. Only external .srt/.vtt sidecars can be detected.");
    }

    private static SettingsValidationItem ValidateFfmpeg()
    {
        return Subtitles.EmbeddedSubtitleProbe.IsFfmpegAvailable()
            ? new("ffmpeg", SettingsValidationSeverity.Ok, "Available for embedded subtitle extraction and removal.")
            : new("ffmpeg", SettingsValidationSeverity.Warning,
                "ffmpeg.exe was not found on PATH. Embedded subtitle extraction and removal will be unavailable.");
    }

    private static SettingsValidationItem ValidateOpenSubtitles(AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.OpenSubtitlesApiKey))
            return new("OpenSubtitles", SettingsValidationSeverity.Warning,
                "API key is empty. Subtitle download will be unavailable.");

        if (settings.SubtitleLanguages.Count == 0)
            return new("OpenSubtitles", SettingsValidationSeverity.Warning,
                "No subtitle languages configured.");

        return new("OpenSubtitles", SettingsValidationSeverity.Ok, "API key configured.");
    }
}
