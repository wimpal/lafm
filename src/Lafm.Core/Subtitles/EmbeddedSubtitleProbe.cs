using System.Diagnostics;
using System.Text.Json;
using Lafm.Core.Media;

namespace Lafm.Core.Subtitles;

public sealed record EmbeddedSubtitleResult(bool Success, string Message);

public static class EmbeddedSubtitleProbe
{
    public static string? FindFfmpegPath()
    {
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

        foreach (var dir in paths)
        {
            var candidate = Path.Combine(dir, "ffmpeg.exe");
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    public static bool IsFfmpegAvailable() => FindFfmpegPath() is not null;

    public static async Task<List<EmbeddedSubtitleStream>> ListStreamsAsync(
        string videoPath, CancellationToken cancellationToken = default)
    {
        var ffprobe = SubtitleDetector.FindFfprobePath();
        if (ffprobe is null)
            return [];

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
        process.StartInfo.ArgumentList.Add("stream=index,codec_name:stream_tags=language,title");
        process.StartInfo.ArgumentList.Add("-of");
        process.StartInfo.ArgumentList.Add("json");
        process.StartInfo.ArgumentList.Add(videoPath);

        process.Start();
        try
        {
            var output = await process.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(output))
                return [];

            return ParseStreamsJson(output);
        }
        catch (OperationCanceledException)
        {
            KillSafe(process);
            throw;
        }
    }

    internal static List<EmbeddedSubtitleStream> ParseStreamsJson(string json)
    {
        var result = new List<EmbeddedSubtitleStream>();

        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("streams", out var streams))
            return result;

        foreach (var stream in streams.EnumerateArray())
        {
            var index = stream.TryGetProperty("index", out var idxProp) ? idxProp.GetInt32() : 0;
            var codec = stream.TryGetProperty("codec_name", out var codecProp) ? codecProp.GetString() ?? "unknown" : "unknown";

            string? language = null;
            string? title = null;
            if (stream.TryGetProperty("tags", out var tags))
            {
                if (tags.TryGetProperty("language", out var langProp))
                    language = langProp.GetString();
                if (tags.TryGetProperty("title", out var titleProp))
                    title = titleProp.GetString();
            }

            var isText = EmbeddedSubtitleStream.IsTextBasedCodec(codec);
            result.Add(new EmbeddedSubtitleStream(index, language, title, codec, isText));
        }

        return result;
    }

    public static async Task<EmbeddedSubtitleResult> ExtractAsync(
        string videoPath, int streamIndex, string outputSrtPath,
        CancellationToken cancellationToken = default)
    {
        var ffmpeg = FindFfmpegPath();
        if (ffmpeg is null)
            return new(false, "ffmpeg.exe was not found on PATH.");

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = ffmpeg,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };

        process.StartInfo.ArgumentList.Add("-v");
        process.StartInfo.ArgumentList.Add("error");
        process.StartInfo.ArgumentList.Add("-i");
        process.StartInfo.ArgumentList.Add(videoPath);
        process.StartInfo.ArgumentList.Add("-map");
        process.StartInfo.ArgumentList.Add($"0:{streamIndex}");
        process.StartInfo.ArgumentList.Add("-c:s");
        process.StartInfo.ArgumentList.Add("srt");
        process.StartInfo.ArgumentList.Add(outputSrtPath);

        process.Start();
        try
        {
            var stderr = await process.StandardError.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

            return process.ExitCode == 0
                ? new(true, $"Extracted to {Path.GetFileName(outputSrtPath)}.")
                : new(false, string.IsNullOrWhiteSpace(stderr) ? "ffmpeg extraction failed." : stderr.Trim());
        }
        catch (OperationCanceledException)
        {
            KillSafe(process);
            throw;
        }
    }

    public static async Task<EmbeddedSubtitleResult> RemoveStreamsAsync(
        string videoPath, IReadOnlyList<int> streamIndicesToRemove,
        CancellationToken cancellationToken = default)
    {
        var ffmpeg = FindFfmpegPath();
        if (ffmpeg is null)
            return new(false, "ffmpeg.exe was not found on PATH.");

        if (streamIndicesToRemove.Count == 0)
            return new(false, "No streams selected for removal.");

        var dir = Path.GetDirectoryName(videoPath)!;
        var ext = Path.GetExtension(videoPath);
        var tempPath = Path.Combine(dir, $".{Path.GetFileNameWithoutExtension(videoPath)}.remux{ext}");

        var args = BuildRemoveArgs(videoPath, streamIndicesToRemove, tempPath);

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = ffmpeg,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };

        foreach (var arg in args)
            process.StartInfo.ArgumentList.Add(arg);

        process.Start();
        try
        {
            var stderr = await process.StandardError.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

            if (process.ExitCode != 0)
            {
                TryDeleteFile(tempPath);
                return new(false, string.IsNullOrWhiteSpace(stderr) ? "ffmpeg remux failed." : stderr.Trim());
            }

            File.Move(tempPath, videoPath, overwrite: true);
            SubtitleDetector.InvalidateCache(videoPath);
            return new(true, $"Removed {streamIndicesToRemove.Count} subtitle stream(s).");
        }
        catch (OperationCanceledException)
        {
            KillSafe(process);
            TryDeleteFile(tempPath);
            throw;
        }
        catch (Exception ex)
        {
            TryDeleteFile(tempPath);
            return new(false, ex.Message);
        }
    }

    internal static List<string> BuildRemoveArgs(string inputPath, IReadOnlyList<int> indicesToRemove, string outputPath)
    {
        var args = new List<string> { "-v", "error", "-i", inputPath, "-map", "0" };

        foreach (var idx in indicesToRemove)
        {
            args.Add("-map");
            args.Add($"-0:{idx}");
        }

        args.Add("-c");
        args.Add("copy");
        args.Add(outputPath);

        return args;
    }

    private static void KillSafe(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch { /* ignore */ }
    }

    private static void TryDeleteFile(string path)
    {
        try { File.Delete(path); } catch { /* ignore */ }
    }
}
