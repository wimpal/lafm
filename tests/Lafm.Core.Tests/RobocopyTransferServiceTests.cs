using Lafm.Core.Settings;
using Lafm.Core.Transfer;

namespace Lafm.Core.Tests;

public sealed class RobocopyTransferServiceTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;

    public RobocopyTransferServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-transfer-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _settings = new AppSettings
        {
            PcMoviesPath = _root,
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
        var folder = Path.Combine(_root, "Movie (2020)");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Movie (2020).mkv"), new string('x', 100));
        File.WriteAllText(Path.Combine(folder, "Movie (2020).srt"), new string('y', 50));

        var bytes = RobocopyTransferService.MeasureFolderTransferBytes(folder, _settings);

        Assert.Equal(150, bytes);
    }

    [Fact]
    public void MeasureFolderTransferBytes_returns_zero_for_empty_folder()
    {
        var folder = Path.Combine(_root, "empty");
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
}
