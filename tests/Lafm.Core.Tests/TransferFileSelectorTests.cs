using Lafm.Core.Settings;
using Lafm.Core.Transfer;

namespace Lafm.Core.Tests;

public sealed class TransferFileSelectorTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;

    public TransferFileSelectorTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-transfer-files-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);

        _settings = new AppSettings
        {
            PcMoviesPath = Path.Combine(_root, "movies"),
            NasMoviesPath = Path.Combine(_root, "nas-movies"),
            PcBooksPath = Path.Combine(_root, "books"),
            NasBooksPath = Path.Combine(_root, "nas-books"),
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".srt", ".nfo"]
        };

        Directory.CreateDirectory(_settings.PcMoviesPath);
        Directory.CreateDirectory(_settings.NasMoviesPath);
        Directory.CreateDirectory(_settings.PcBooksPath);
        Directory.CreateDirectory(_settings.NasBooksPath);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void Movies_include_only_video_and_sidecar_files()
    {
        var folder = Path.Combine(_settings.PcMoviesPath, "Film (2020)");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Film (2020).mkv"), "x");
        File.WriteAllText(Path.Combine(folder, "Film (2020).srt"), "y");
        File.WriteAllText(Path.Combine(folder, "readme.txt"), "z");
        File.WriteAllText(Path.Combine(folder, "cover.jpg"), "img");

        var files = TransferFileSelector.GetTransferFiles(folder, _settings);

        Assert.Equal(2, files.Count);
        Assert.Contains(files, f => f.EndsWith(".mkv", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(files, f => f.EndsWith(".srt", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Books_include_comic_and_ebook_files()
    {
        var folder = Path.Combine(_settings.PcBooksPath, "Batman");
        var issue = Path.Combine(folder, "Issue 01");
        Directory.CreateDirectory(issue);
        File.WriteAllText(Path.Combine(issue, "Batman 01.cbr"), "comic");
        File.WriteAllText(Path.Combine(issue, "Batman 01.cbz"), "comic2");
        File.WriteAllText(Path.Combine(folder, "notes.txt"), "notes");
        File.WriteAllText(Path.Combine(folder, "cover.jpg"), "img");

        var files = TransferFileSelector.GetTransferFiles(folder, _settings);

        Assert.Equal(4, files.Count);
        Assert.Contains(files, f => f.EndsWith(".cbr", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(files, f => f.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(files, f => f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(files, f => f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void MeasureFolderTransferBytes_includes_book_files()
    {
        var folder = Path.Combine(_settings.PcBooksPath, "Dune");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Dune.epub"), new string('x', 100));
        File.WriteAllText(Path.Combine(folder, "Dune.cbz"), new string('y', 40));

        var bytes = RobocopyTransferService.MeasureFolderTransferBytes(folder, _settings);

        Assert.Equal(140, bytes);
    }
}
