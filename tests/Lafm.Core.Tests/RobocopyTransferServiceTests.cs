using System.Diagnostics;
using Lafm.Core.Settings;
using Lafm.Core.Transfer;

namespace Lafm.Core.Tests;

public sealed class RobocopyTransferServiceTests : IDisposable
{
    private readonly string _root;
    private readonly string _pcMovies;
    private readonly string _nasMovies;
    private readonly AppSettings _settings;

    public RobocopyTransferServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-transfer-test-" + Guid.NewGuid().ToString("N"));
        _pcMovies = Path.Combine(_root, "pc", "movies");
        _nasMovies = Path.Combine(_root, "nas", "movies");
        Directory.CreateDirectory(_pcMovies);
        Directory.CreateDirectory(_nasMovies);
        _settings = new AppSettings
        {
            PcMoviesPath = _pcMovies,
            NasMoviesPath = _nasMovies,
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".srt"]
        };
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void MeasureFolderTransferBytes_includes_video_and_sidecar_files()
    {
        var folder = Path.Combine(_pcMovies, "Movie (2020)");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Movie (2020).mkv"), new string('x', 100));
        File.WriteAllText(Path.Combine(folder, "Movie (2020).srt"), new string('y', 50));

        var bytes = RobocopyTransferService.MeasureFolderTransferBytes(folder, _settings);

        Assert.Equal(150, bytes);
    }

    [Fact]
    public void MeasureFolderTransferBytes_returns_zero_for_empty_folder()
    {
        var folder = Path.Combine(_pcMovies, "empty");
        Directory.CreateDirectory(folder);

        var bytes = RobocopyTransferService.MeasureFolderTransferBytes(folder, _settings);

        Assert.Equal(0, bytes);
    }

    [Fact]
    public void KillActiveTransfer_when_no_process_is_running_does_not_throw()
    {
        var service = new RobocopyTransferService();
        service.KillActiveTransfer();
    }

    [Fact]
    public void SumMatchedDestBytes_sums_only_tracked_source_files()
    {
        var sourceFolder = Path.Combine(_pcMovies, "Movie (2020)");
        Directory.CreateDirectory(sourceFolder);
        var mkv = Path.Combine(sourceFolder, "Movie (2020).mkv");
        var srt = Path.Combine(sourceFolder, "Movie (2020).srt");
        File.WriteAllText(mkv, new string('x', 100));
        File.WriteAllText(srt, new string('y', 50));

        var destFolder = Path.Combine(_nasMovies, "Movie (2020)");
        Directory.CreateDirectory(destFolder);
        File.WriteAllText(Path.Combine(destFolder, "Movie (2020).mkv"), new string('x', 100));
        File.WriteAllText(Path.Combine(destFolder, "Movie (2020).srt"), new string('y', 50));
        File.WriteAllText(Path.Combine(destFolder, "extra.txt"), new string('z', 999));

        var sourceFiles = new List<string> { mkv, srt };
        var destIndex = RobocopyTransferService.BuildDestFileIndex(destFolder);
        var bytes = RobocopyTransferService.SumMatchedDestBytes(sourceFolder, sourceFiles, destIndex);

        Assert.Equal(150, bytes);
    }

    [Fact]
    public void VerifyTransferredFiles_succeeds_when_all_files_match()
    {
        var (sourceFolder, destFolder, files, sizes) = CreateMoviePair(
            ("Movie (2020).mkv", 100),
            ("Movie (2020).srt", 50));

        var results = RobocopyTransferService.VerifyTransferredFiles(
            sourceFolder,
            destFolder,
            files,
            sizes,
            bytesTotal: 150,
            filesTotal: 2,
            DateTime.UtcNow,
            Stopwatch.StartNew());

        Assert.Equal(2, results.Count);
        Assert.All(results, r => Assert.True(r.Success));
    }

    [Fact]
    public void VerifyTransferredFiles_flags_missing_file()
    {
        var (sourceFolder, destFolder, files, sizes) = CreateMoviePair(
            ("Movie (2020).mkv", 100),
            ("Movie (2020).srt", 50));
        File.Delete(Path.Combine(destFolder, "Movie (2020).srt"));

        var results = RobocopyTransferService.VerifyTransferredFiles(
            sourceFolder,
            destFolder,
            files,
            sizes,
            bytesTotal: 150,
            filesTotal: 2,
            DateTime.UtcNow,
            Stopwatch.StartNew());

        Assert.Contains(results, r => !r.Success && r.Error == "File not found on NAS after copy.");
    }

    [Fact]
    public void VerifyTransferredFiles_flags_size_mismatch()
    {
        var (sourceFolder, destFolder, files, sizes) = CreateMoviePair(
            ("Movie (2020).mkv", 100),
            ("Movie (2020).srt", 50));
        File.WriteAllText(Path.Combine(destFolder, "Movie (2020).srt"), new string('z', 40));

        var results = RobocopyTransferService.VerifyTransferredFiles(
            sourceFolder,
            destFolder,
            files,
            sizes,
            bytesTotal: 150,
            filesTotal: 2,
            DateTime.UtcNow,
            Stopwatch.StartNew());

        var failed = Assert.Single(results, r => !r.Success);
        Assert.Contains("Size mismatch (local 50, NAS 40)", failed.Error);
    }

    [Fact]
    public void VerifyTransferredFiles_handles_many_files()
    {
        var sourceFolder = Path.Combine(_pcMovies, "Season 1");
        Directory.CreateDirectory(sourceFolder);
        var destFolder = Path.Combine(_nasMovies, "Season 1");
        Directory.CreateDirectory(destFolder);

        var files = new List<string>();
        var sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i <= 120; i++)
        {
            var name = $"Episode {i:D2}.mkv";
            var src = Path.Combine(sourceFolder, name);
            var dest = Path.Combine(destFolder, name);
            var content = new string('a', 10 + i);
            File.WriteAllText(src, content);
            File.WriteAllText(dest, content);
            var rel = Path.GetRelativePath(sourceFolder, src);
            files.Add(src);
            sizes[rel] = content.Length;
        }

        var bytesTotal = sizes.Values.Sum();
        var results = RobocopyTransferService.VerifyTransferredFiles(
            sourceFolder,
            destFolder,
            files,
            sizes,
            bytesTotal,
            files.Count,
            DateTime.UtcNow,
            Stopwatch.StartNew());

        Assert.Equal(120, results.Count);
        Assert.All(results, r => Assert.True(r.Success));
    }

    [Fact]
    public async Task CopyFoldersToNasAsync_skips_robocopy_and_verifies_when_already_complete()
    {
        var (sourceFolder, destFolder, _, _) = CreateMoviePair(
            ("Movie (2020).mkv", 100),
            ("Movie (2020).srt", 50));
        Assert.Equal(
            NasPathMapper.GetDefaultNasDestinationFolder(sourceFolder, _settings),
            destFolder);

        var service = new RobocopyTransferService();
        var summary = await service.CopyFoldersToNasAsync([sourceFolder], _settings);

        Assert.Equal(2, summary.SuccessCount);
        Assert.Equal(0, summary.FailureCount);
    }

    private (string SourceFolder, string DestFolder, List<string> Files, Dictionary<string, long> Sizes) CreateMoviePair(
        params (string Name, int Length)[] files)
    {
        var sourceFolder = Path.Combine(_pcMovies, "Movie (2020)");
        Directory.CreateDirectory(sourceFolder);
        var destFolder = Path.Combine(_nasMovies, "Movie (2020)");
        Directory.CreateDirectory(destFolder);

        var filePaths = new List<string>();
        var sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, length) in files)
        {
            var content = new string('x', length);
            var src = Path.Combine(sourceFolder, name);
            var dest = Path.Combine(destFolder, name);
            File.WriteAllText(src, content);
            File.WriteAllText(dest, content);
            filePaths.Add(src);
            sizes[Path.GetRelativePath(sourceFolder, src)] = length;
        }

        return (sourceFolder, destFolder, filePaths, sizes);
    }
}
