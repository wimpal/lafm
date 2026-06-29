using Lafm.Core.Settings;
using Lafm.Core.State;
using Lafm.Core.Transfer;

namespace Lafm.Core.Tests;

public class TransferQueueServiceTests : IDisposable
{
    private readonly string _root;

    public TransferQueueServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-transfer-queue-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* ignore */ }
    }

    [Fact]
    public async Task RunAsync_reports_queue_wide_progress_for_multiple_folders()
    {
        var moviesPc = Path.Combine(_root, "movies");
        var moviesNas = Path.Combine(_root, "nas-movies");
        Directory.CreateDirectory(moviesPc);
        Directory.CreateDirectory(moviesNas);

        var folderA = Path.Combine(moviesPc, "Alpha");
        var folderB = Path.Combine(moviesPc, "Beta");
        Directory.CreateDirectory(folderA);
        Directory.CreateDirectory(folderB);
        await File.WriteAllTextAsync(Path.Combine(folderA, "a.mkv"), new string('a', 1024));
        await File.WriteAllTextAsync(Path.Combine(folderB, "b.mkv"), new string('b', 2048));

        var settings = new AppSettings
        {
            PcMoviesPath = moviesPc,
            NasMoviesPath = moviesNas
        };

        var queue = new List<TransferQueueItem>
        {
            new() { SourcePath = folderA },
            new() { SourcePath = folderB }
        };

        TransferProgressInfo? last = null;
        var maxBatchCompleted = 0L;
        var progress = new Progress<TransferProgressInfo>(info =>
        {
            last = info;
            maxBatchCompleted = Math.Max(maxBatchCompleted, info.BatchBytesCompleted);
        });

        var service = new TransferQueueService(new RobocopyTransferService());
        await service.RunAsync(queue, settings, progress);

        Assert.NotNull(last);
        Assert.Equal(2, last!.JobCount);
        Assert.Equal(3072, last.BatchBytesTotal);
        Assert.Equal(3072, maxBatchCompleted);
        Assert.Equal(QueueItemStatus.Completed, queue[0].Status);
        Assert.Equal(QueueItemStatus.Completed, queue[1].Status);
    }
}
