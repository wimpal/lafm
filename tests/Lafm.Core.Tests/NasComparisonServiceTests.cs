using Lafm.Core.Settings;
using Lafm.Core.Transfer;

namespace Lafm.Core.Tests;

public class NasComparisonServiceTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;
    private readonly NasComparisonService _service = new();

    public NasComparisonServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-nas-compare-" + Guid.NewGuid().ToString("N"));
        _settings = new AppSettings
        {
            PcMoviesPath = Path.Combine(_root, "pc-movies"),
            NasMoviesPath = Path.Combine(_root, "nas-movies"),
            PcSeriesPath = Path.Combine(_root, "pc-series"),
            NasShowsPath = Path.Combine(_root, "nas-shows"),
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".nfo"]
        };
        Directory.CreateDirectory(_settings.PcMoviesPath);
        Directory.CreateDirectory(_settings.NasMoviesPath);
        Directory.CreateDirectory(_settings.PcSeriesPath);
        Directory.CreateDirectory(_settings.NasShowsPath);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void Compare_reports_missing_destination()
    {
        var movie = Path.Combine(_settings.PcMoviesPath, "Missing (2020)");
        Directory.CreateDirectory(movie);
        File.WriteAllText(Path.Combine(movie, "Missing (2020).mkv"), "x");

        var result = _service.Compare(movie, _settings);

        Assert.Equal(NasComparisonStatus.Missing, result.Status);
    }

    [Fact]
    public void Compare_reports_complete_when_counts_and_bytes_match()
    {
        var movie = Path.Combine(_settings.PcMoviesPath, "Done (2020)");
        var nas = Path.Combine(_settings.NasMoviesPath, "Done (2020)");
        Directory.CreateDirectory(movie);
        Directory.CreateDirectory(nas);
        File.WriteAllText(Path.Combine(movie, "Done (2020).mkv"), "same");
        File.WriteAllText(Path.Combine(nas, "Done (2020).mkv"), "same");

        var result = _service.Compare(movie, _settings);

        Assert.Equal(NasComparisonStatus.Complete, result.Status);
    }
}
