using Lafm.Core.Settings;

namespace Lafm.Core.Tests;

public class SettingsValidationServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "lafm-settings-validation-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void Validate_reports_existing_media_paths()
    {
        Directory.CreateDirectory(_root);
        var settings = new AppSettings
        {
            PcMoviesPath = _root,
            PcDocumentariesPath = _root,
            PcSeriesPath = _root,
            NasMoviesPath = _root,
            NasDocumentariesPath = _root,
            NasShowsPath = _root,
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".nfo"]
        };

        var results = new SettingsValidationService().Validate(settings);

        Assert.Contains(results, r => r.Name == "PC Movies" && r.Severity == SettingsValidationSeverity.Ok);
        Assert.Contains(results, r => r.Name == "PC Documentaries" && r.Severity == SettingsValidationSeverity.Ok);
        Assert.DoesNotContain(results, r => r.Name.EndsWith("extensions") && r.Severity == SettingsValidationSeverity.Error);
    }
}
