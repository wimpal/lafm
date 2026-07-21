using System.Diagnostics;
using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.Core.Transfer;

public sealed class RobocopyTransferService
{
    private readonly object _activeProcessGate = new();
    private Process? _activeRobocopyProcess;

    private const int RobocopyThreads = 8;
    private const int ProgressPollMilliseconds = 1000;
    private const int FinalizePollMilliseconds = 300;
    private const double JobCopyPhaseEnd = 85;
    private const double JobVerifyPhaseStart = 85;

    private sealed class TransferJobPlan
    {
        public required string SourceFolder { get; init; }
        public required List<string> Files { get; init; }
        public required Dictionary<string, long> SourceFileSizes { get; init; }
        public long BytesTotal { get; init; }
    }

    private sealed class TransferBatchState
    {
        public long BatchBytesTotal { get; init; }
        public long BatchBytesCompleted { get; set; }
    }

    public Task<TransferSummary> CopyFolderToNasAsync(
        string sourceFolder,
        AppSettings settings,
        IProgress<TransferProgressInfo>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var folders = TransferScopeResolver.ResolveFolders(sourceFolder, settings);
        return CopyFoldersToNasAsync(folders, settings, progress, cancellationToken);
    }

    public async Task<TransferSummary> CopyFoldersToNasAsync(
        IReadOnlyList<string> sourceFolders,
        AppSettings settings,
        IProgress<TransferProgressInfo>? progress = null,
        CancellationToken cancellationToken = default,
        IReadOnlyDictionary<string, string>? nasParentOverridesBySource = null)
    {
        if (sourceFolders.Count == 0)
        {
            Report(progress, TransferPhase.Failed, 0, 0, "No folders to copy.");
            return new TransferSummary { Items = [] };
        }

        var jobTypeLabel = TransferScopeResolver.GetJobTypeLabel(sourceFolders[0], settings);
        var plans = sourceFolders
            .Select(f => CreateJobPlan(f, settings))
            .ToList();

        var batch = new TransferBatchState
        {
            BatchBytesTotal = plans.Sum(p => p.BytesTotal)
        };

        var allResults = new List<TransferItemResult>();
        var jobCount = plans.Count;

        for (var jobIndex = 0; jobIndex < jobCount; jobIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var plan = plans[jobIndex];
            var folderName = Path.GetFileName(plan.SourceFolder);
            try
            {
                var jobResults = await CopySingleFolderToNasAsync(
                    plan,
                    settings,
                    jobIndex + 1,
                    jobCount,
                    jobTypeLabel,
                    folderName,
                    batch,
                    progress,
                    cancellationToken,
                    nasParentOverridesBySource).ConfigureAwait(false);
                allResults.AddRange(jobResults);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                allResults.Add(new TransferItemResult(
                    plan.SourceFolder,
                    string.Empty,
                    false,
                    $"Unexpected transfer error: {ex.Message}"));

                var completedBytes = batch.BatchBytesCompleted + plan.BytesTotal;
                var overallPercent = batch.BatchBytesTotal > 0
                    ? Math.Min(100, completedBytes / (double)batch.BatchBytesTotal * 100)
                    : 0;

                Report(progress, TransferPhase.Failed, overallPercent, 0,
                    $"Failed \"{folderName}\": {ex.Message}",
                    currentFolderName: folderName,
                    jobIndex: jobIndex + 1,
                    jobCount: jobCount,
                    jobTypeLabel: jobTypeLabel,
                    batch: batch,
                    batchBytesCompleted: completedBytes);
            }

            batch.BatchBytesCompleted += plan.BytesTotal;
        }

        var summary = new TransferSummary { Items = allResults };
        Report(progress, TransferPhase.Complete, 100, 100, summary.FormatSummaryMessage(),
            batch: batch, jobIndex: jobCount, jobCount: jobCount, jobTypeLabel: jobTypeLabel);

        return summary;
    }

    public void KillActiveTransfer()
    {
        Process? process;
        lock (_activeProcessGate)
        {
            process = _activeRobocopyProcess;
        }

        if (process is null)
            return;

        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch { /* ignore */ }
    }

    public static long MeasureFolderTransferBytes(string sourceFolder, AppSettings settings)
    {
        var files = GetTransferFiles(sourceFolder, settings);
        return files.Sum(f => new FileInfo(f).Length);
    }

    private static TransferJobPlan CreateJobPlan(string sourceFolder, AppSettings settings)
    {
        var files = GetTransferFiles(sourceFolder, settings);
        var sourceFileSizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        long bytesTotal = 0;
        foreach (var file in files)
        {
            var rel = Path.GetRelativePath(sourceFolder, file);
            var length = new FileInfo(file).Length;
            sourceFileSizes[rel] = length;
            bytesTotal += length;
        }

        return new TransferJobPlan
        {
            SourceFolder = sourceFolder,
            Files = files,
            SourceFileSizes = sourceFileSizes,
            BytesTotal = bytesTotal
        };
    }

    private async Task<IReadOnlyList<TransferItemResult>> CopySingleFolderToNasAsync(
        TransferJobPlan plan,
        AppSettings settings,
        int jobIndex,
        int jobCount,
        string jobTypeLabel,
        string folderName,
        TransferBatchState batch,
        IProgress<TransferProgressInfo>? progress,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<string, string>? nasParentOverridesBySource = null)
    {
        var results = new List<TransferItemResult>();
        var sourceFolder = plan.SourceFolder;
        string? nasParentOverride = null;
        if (nasParentOverridesBySource is not null)
        {
            var key = Path.GetFullPath(sourceFolder);
            nasParentOverridesBySource.TryGetValue(key, out nasParentOverride);
        }
        var filesToTransfer = plan.Files;
        var bytesTotal = plan.BytesTotal;
        var filesTotal = filesToTransfer.Count;
        var startedAt = DateTime.UtcNow;
        var stopwatch = Stopwatch.StartNew();

        var batchBytesAtJobStart = batch.BatchBytesCompleted;

        if (NasPathMapper.GetNasRoot(sourceFolder, settings) is null)
        {
            Report(progress, TransferPhase.Failed, 0, 0,
                "Path is not under configured PC Movies, Documentaries, or Series folder.",
                currentFolderName: folderName, jobIndex: jobIndex, jobCount: jobCount,
                jobTypeLabel: jobTypeLabel, batch: batch, batchBytesCompleted: batchBytesAtJobStart);
            results.Add(new TransferItemResult(
                sourceFolder, string.Empty, false,
                "Path is not under configured PC Movies, Documentaries, or Series folder."));
            return results;
        }

        var destFolder = NasPathMapper.ResolveNasDestinationFolder(sourceFolder, settings, nasParentOverride);
        Directory.CreateDirectory(destFolder);

        var speedTracker = new TransferSpeedTracker();
        speedTracker.Reset();

        void ReportJobPhase(
            TransferPhase phase,
            double jobPercent,
            string message,
            string? currentFileName = null,
            int filesCompleted = 0,
            long jobBytesCompleted = 0,
            TransferSpeedTracker? tracker = null)
        {
            var batchBytesCompleted = batchBytesAtJobStart + jobBytesCompleted;
            var overallPercent = batch.BatchBytesTotal > 0
                ? Math.Min(100, batchBytesCompleted / (double)batch.BatchBytesTotal * 100)
                : jobPercent;

            Report(progress, phase, overallPercent, jobPercent, message,
                currentFileName: currentFileName,
                currentFolderName: folderName,
                jobIndex: jobIndex, jobCount: jobCount,
                jobTypeLabel: jobTypeLabel,
                filesCompleted: filesCompleted, filesTotal: filesTotal,
                bytesCompleted: jobBytesCompleted, bytesTotal: bytesTotal,
                batch: batch, batchBytesCompleted: batchBytesCompleted,
                speedTracker: tracker);
        }

        ReportJobPhase(TransferPhase.Preparing, 0,
            $"\"{folderName}\" — scanning {filesTotal} file(s) ({TransferProgressInfo.FormatBytes(bytesTotal)})...");

        if (filesTotal == 0)
        {
            ReportJobPhase(TransferPhase.Failed, 0, $"No video or sidecar files found in \"{folderName}\".");
            return results;
        }

        var destBytesBefore = GetJobBytesOnDest(destFolder, sourceFolder, filesToTransfer);
        var alreadyComplete = destBytesBefore >= bytesTotal;
        var sourceFileSizes = plan.SourceFileSizes;

        ReportJobPhase(
            alreadyComplete ? TransferPhase.Verifying : TransferPhase.Copying,
            alreadyComplete ? JobVerifyPhaseStart : 2,
            alreadyComplete
                ? $"\"{folderName}\" — already on NAS, checking files..."
                : $"\"{folderName}\" — starting copy of {filesTotal} file(s) ({TransferProgressInfo.FormatBytes(bytesTotal)})...",
            jobBytesCompleted: Math.Min(destBytesBefore, bytesTotal),
            tracker: speedTracker);

        if (!alreadyComplete)
        {
            var exitCode = await RunRobocopyAsync(
                sourceFolder, destFolder, destBytesBefore, bytesTotal, filesTotal,
                folderName, jobIndex, jobCount, jobTypeLabel,
                batch, batchBytesAtJobStart, filesToTransfer,
                progress, speedTracker, cancellationToken).ConfigureAwait(false);

            if (exitCode >= 8)
            {
                stopwatch.Stop();
                ReportJobPhase(TransferPhase.Failed, 0,
                    $"Robocopy failed for \"{folderName}\" (exit code {exitCode}).");
                results.Add(new TransferItemResult(
                    sourceFolder, destFolder, false,
                    $"Robocopy failed with exit code {exitCode}.",
                    bytesTotal,
                    filesTotal,
                    startedAt,
                    DateTime.UtcNow,
                    CalculateAverageMegabytesPerSecond(bytesTotal, stopwatch.Elapsed),
                    BuildDiagnosticHint(bytesTotal, filesTotal, stopwatch.Elapsed)));
                return results;
            }
        }

        ReportJobPhase(TransferPhase.Verifying, JobVerifyPhaseStart,
            $"\"{folderName}\" — verifying {filesTotal} file(s)...",
            filesCompleted: 0,
            jobBytesCompleted: bytesTotal);

        cancellationToken.ThrowIfCancellationRequested();
        var verifyResults = VerifyTransferredFiles(
            sourceFolder,
            destFolder,
            filesToTransfer,
            sourceFileSizes,
            bytesTotal,
            filesTotal,
            startedAt,
            stopwatch);
        results.AddRange(verifyResults);

        ReportJobPhase(TransferPhase.Verifying, 100,
            $"\"{folderName}\" — verified {filesTotal} file(s).",
            filesCompleted: filesTotal,
            jobBytesCompleted: bytesTotal);

        return results;
    }

    private static double CalculateAverageMegabytesPerSecond(long bytes, TimeSpan elapsed) =>
        elapsed.TotalSeconds <= 0 ? 0 : bytes / 1024d / 1024d / elapsed.TotalSeconds;

    private static string BuildDiagnosticHint(long bytes, int fileCount, TimeSpan elapsed)
    {
        var mbps = CalculateAverageMegabytesPerSecond(bytes, elapsed);
        if (fileCount > 500)
            return "Many small files can reduce copy speed.";
        if (mbps > 0 && mbps < 25)
            return "Speed is low for a wired LAN; check Wi-Fi, NAS load, or link speed.";
        return string.Empty;
    }

    private async Task<int> RunRobocopyAsync(
        string source,
        string dest,
        long destBytesBefore,
        long bytesTotal,
        int filesTotal,
        string folderName,
        int jobIndex,
        int jobCount,
        string jobTypeLabel,
        TransferBatchState batch,
        long batchBytesAtJobStart,
        List<string> filesToTransfer,
        IProgress<TransferProgressInfo>? progress,
        TransferSpeedTracker speedTracker,
        CancellationToken cancellationToken)
    {
        var args = $"\"{source}\" \"{dest}\" /E /COPY:DAT /DCOPY:DAT /R:2 /W:2 /MT:{RobocopyThreads} /J " +
                   "/NFL /NDL /NJH /NJS /NC /NS /BYTES";
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "robocopy",
                Arguments = args,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var cancelRegistration = cts.Token.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch { /* ignore */ }
        });

        var pollTask = PollCopyProgressAsync(
            dest, source, filesToTransfer, destBytesBefore, bytesTotal, filesTotal,
            folderName, jobIndex, jobCount, jobTypeLabel,
            batch, batchBytesAtJobStart,
            progress, speedTracker, cts.Token);

        process.Start();
        SetActiveRobocopyProcess(process);
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch { /* ignore */ }

            throw;
        }
        finally
        {
            ClearActiveRobocopyProcess(process);
        }

        await cts.CancelAsync().ConfigureAwait(false);
        try { await pollTask.ConfigureAwait(false); } catch (OperationCanceledException) { }

        return process.ExitCode;
    }

    private void SetActiveRobocopyProcess(Process process)
    {
        lock (_activeProcessGate)
            _activeRobocopyProcess = process;
    }

    private void ClearActiveRobocopyProcess(Process process)
    {
        lock (_activeProcessGate)
        {
            if (ReferenceEquals(_activeRobocopyProcess, process))
                _activeRobocopyProcess = null;
        }
    }

    internal static Dictionary<string, long> BuildDestFileIndex(string destFolder)
    {
        var index = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(destFolder))
            return index;

        foreach (var file in Directory.EnumerateFiles(destFolder, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(destFolder, file);
            try { index[rel] = new FileInfo(file).Length; }
            catch { /* ignore */ }
        }

        return index;
    }

    internal static long SumMatchedDestBytes(
        string sourceFolder,
        IReadOnlyList<string> sourceFiles,
        IReadOnlyDictionary<string, long> destIndex)
    {
        long total = 0;
        foreach (var srcFile in sourceFiles)
        {
            var rel = Path.GetRelativePath(sourceFolder, srcFile);
            if (destIndex.TryGetValue(rel, out var length))
                total += length;
        }

        return total;
    }

    internal static IReadOnlyList<TransferItemResult> VerifyTransferredFiles(
        string sourceFolder,
        string destFolder,
        IReadOnlyList<string> filesToTransfer,
        IReadOnlyDictionary<string, long> sourceFileSizes,
        long bytesTotal,
        int filesTotal,
        DateTime startedAt,
        Stopwatch stopwatch)
    {
        var destIndex = BuildDestFileIndex(destFolder);
        var finishedAt = DateTime.UtcNow;
        var averageSpeed = CalculateAverageMegabytesPerSecond(bytesTotal, stopwatch.Elapsed);
        var diagnosticHint = BuildDiagnosticHint(bytesTotal, filesTotal, stopwatch.Elapsed);
        var results = new List<TransferItemResult>(filesToTransfer.Count);

        foreach (var srcFile in filesToTransfer)
        {
            var rel = Path.GetRelativePath(sourceFolder, srcFile);
            var destFile = Path.Combine(destFolder, rel);
            var srcLen = sourceFileSizes[rel];

            if (!destIndex.TryGetValue(rel, out var destLen))
            {
                results.Add(new TransferItemResult(srcFile, destFile, false, "File not found on NAS after copy.",
                    bytesTotal, filesTotal, startedAt, finishedAt, averageSpeed, diagnosticHint));
                continue;
            }

            if (srcLen != destLen)
            {
                results.Add(new TransferItemResult(srcFile, destFile, false,
                    $"Size mismatch (local {srcLen}, NAS {destLen}).",
                    bytesTotal, filesTotal, startedAt, finishedAt, averageSpeed, diagnosticHint));
                continue;
            }

            results.Add(new TransferItemResult(srcFile, destFile, true, null,
                bytesTotal, filesTotal, startedAt, finishedAt, averageSpeed, diagnosticHint));
        }

        return results;
    }

    private static async Task PollCopyProgressAsync(
        string destFolder,
        string sourceFolder,
        List<string> filesToTransfer,
        long destBytesBefore,
        long bytesTotal,
        int filesTotal,
        string folderName,
        int jobIndex,
        int jobCount,
        string jobTypeLabel,
        TransferBatchState batch,
        long batchBytesAtJobStart,
        IProgress<TransferProgressInfo>? progress,
        TransferSpeedTracker speedTracker,
        CancellationToken cancellationToken)
    {
        var lastCopied = Math.Max(0L, destBytesBefore);
        var pollDelayMilliseconds = ProgressPollMilliseconds;
        var bytesComplete = false;

        while (!cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(pollDelayMilliseconds, cancellationToken).ConfigureAwait(false);
            var destIndex = BuildDestFileIndex(destFolder);
            var copied = SumMatchedDestBytes(sourceFolder, filesToTransfer, destIndex);
            copied = Math.Max(destBytesBefore, Math.Min(bytesTotal, copied));
            var delta = copied - lastCopied;
            lastCopied = copied;

            var jobRatio = bytesTotal > 0 ? copied / (double)bytesTotal : 0;
            var jobPercent = 2 + jobRatio * (JobCopyPhaseEnd - 2);
            var batchBytesCompleted = batchBytesAtJobStart + copied;
            var overallPercent = batch.BatchBytesTotal > 0
                ? Math.Min(99, batchBytesCompleted / (double)batch.BatchBytesTotal * 100)
                : jobPercent;
            var dataPercent = (int)(jobRatio * 100);
            var speed = speedTracker.UpdateDelta(delta);
            bytesComplete = bytesTotal > 0 && copied >= bytesTotal;
            pollDelayMilliseconds = bytesComplete ? FinalizePollMilliseconds : ProgressPollMilliseconds;
            var phase = bytesComplete ? TransferPhase.Finalizing : TransferPhase.Copying;
            var message = bytesComplete
                ? $"\"{folderName}\" — waiting for NAS to finish writing ({TransferProgressInfo.FormatBytes(bytesTotal)})..."
                : $"\"{folderName}\" — {dataPercent}% copied ({TransferProgressInfo.FormatBytes(copied)} / {TransferProgressInfo.FormatBytes(bytesTotal)})";

            Report(progress, phase, overallPercent, jobPercent, message,
                currentFolderName: folderName,
                jobIndex: jobIndex, jobCount: jobCount,
                jobTypeLabel: jobTypeLabel,
                filesTotal: filesTotal,
                bytesCompleted: copied, bytesTotal: bytesTotal,
                batch: batch, batchBytesCompleted: batchBytesCompleted,
                bytesPerSecond: speed);
        }
    }

    private static long GetJobBytesOnDest(
        string destFolder,
        string sourceFolder,
        IReadOnlyList<string> sourceFiles)
    {
        var destIndex = BuildDestFileIndex(destFolder);
        return SumMatchedDestBytes(sourceFolder, sourceFiles, destIndex);
    }

    private static void Report(
        IProgress<TransferProgressInfo>? progress,
        TransferPhase phase,
        double overallPercent,
        double jobPercent,
        string message,
        string? currentFileName = null,
        string? currentFolderName = null,
        int jobIndex = 0,
        int jobCount = 0,
        string jobTypeLabel = "Movie",
        int filesCompleted = 0,
        int filesTotal = 0,
        long bytesCompleted = 0,
        long bytesTotal = 0,
        TransferBatchState? batch = null,
        long batchBytesCompleted = 0,
        TransferSpeedTracker? speedTracker = null,
        double bytesPerSecond = -1)
    {
        var speed = bytesPerSecond >= 0
            ? bytesPerSecond
            : speedTracker?.UpdateDelta(0) ?? 0;

        progress?.Report(new TransferProgressInfo
        {
            Phase = phase,
            OverallPercent = overallPercent,
            JobPercent = jobPercent,
            Message = message,
            CurrentFileName = currentFileName,
            CurrentFolderName = currentFolderName,
            JobIndex = jobIndex,
            JobCount = jobCount,
            JobTypeLabel = jobTypeLabel,
            FilesCompleted = filesCompleted,
            FilesTotal = filesTotal,
            BytesCompleted = bytesCompleted,
            BytesTotal = bytesTotal,
            BatchBytesTotal = batch?.BatchBytesTotal ?? 0,
            BatchBytesCompleted = batchBytesCompleted,
            BytesPerSecond = phase is TransferPhase.Copying or TransferPhase.Finalizing ? speed : 0
        });
    }

    private static List<string> GetTransferFiles(string folder, AppSettings settings)
    {
        var files = new List<string>();
        foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
        {
            if (MediaItemDetector.IsVideoFile(file, settings)
                || MediaItemDetector.IsSidecarFile(file, settings))
                files.Add(file);
        }

        return files;
    }

}
