using System.Collections.Concurrent;
using System.Diagnostics;
using Lafm.Core.Settings;

namespace Lafm.Core.Media;

public static class SubtitleDetector
{
    private static readonly ConcurrentDictionary<string, bool> EmbeddedCache = new(StringComparer.OrdinalIgnoreCase);

    public static string? FindFfprobePath()
    {
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

        foreach (var dir in paths)
        {
            var candidate = Path.Combine(dir, "ffprobe.exe");
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    public static bool IsFfprobeAvailable() => FindFfprobePath() is not null;

    public static async Task<bool> HasSubtitlesAsync(string videoPath, AppSettings settings, CancellationToken cancellationToken = default)
    {
        if (MediaItemDetector.HasExternalSubtitles(videoPath, settings))
            return true;

        return await HasEmbeddedSubtitlesAsync(videoPath, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<bool> HasEmbeddedSubtitlesAsync(string videoPath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(videoPath))
            return false;

        var cacheKey = BuildCacheKey(videoPath);
        if (EmbeddedCache.TryGetValue(cacheKey, out var cached))
            return cached;

        var ffprobe = FindFfprobePath();
        if (ffprobe is null)
            return false;

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = ffprobe,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };

        process.StartInfo.ArgumentList.Add("-v");
        process.StartInfo.ArgumentList.Add("error");
        process.StartInfo.ArgumentList.Add("-select_streams");
        process.StartInfo.ArgumentList.Add("s");
        process.StartInfo.ArgumentList.Add("-show_entries");
        process.StartInfo.ArgumentList.Add("stream=index");
        process.StartInfo.ArgumentList.Add("-of");
        process.StartInfo.ArgumentList.Add("csv=p=0");
        process.StartInfo.ArgumentList.Add(videoPath);

        process.Start();
        try
        {
            var output = await process.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            var hasEmbedded = process.ExitCode == 0 && !string.IsNullOrWhiteSpace(output);
            EmbeddedCache[cacheKey] = hasEmbedded;
            return hasEmbedded;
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
    }

    public static void InvalidateCache(string videoPath)
    {
        var keysToRemove = EmbeddedCache.Keys
            .Where(k => k.StartsWith(Path.GetFullPath(videoPath), StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var key in keysToRemove)
            EmbeddedCache.TryRemove(key, out _);
    }

    private static string BuildCacheKey(string videoPath)
    {
        var info = new FileInfo(videoPath);
        return $"{info.FullName}|{info.LastWriteTimeUtc.Ticks}";
    }
}
