using System.Diagnostics;
using System.Globalization;
using Lafm.Core.Media;

namespace Lafm.Core.Subtitles;

public static class VideoDurationProbe
{
    public static async Task<TimeSpan?> TryGetDurationAsync(string videoPath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(videoPath))
            return null;

        var ffprobe = SubtitleDetector.FindFfprobePath();
        if (ffprobe is null)
            return null;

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
        process.StartInfo.ArgumentList.Add("-show_entries");
        process.StartInfo.ArgumentList.Add("format=duration");
        process.StartInfo.ArgumentList.Add("-of");
        process.StartInfo.ArgumentList.Add("default=noprint_wrappers=1:nokey=1");
        process.StartInfo.ArgumentList.Add(videoPath);

        process.Start();
        try
        {
            var output = await process.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            if (process.ExitCode != 0)
                return null;

            var trimmed = output.Trim();
            if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds))
                return null;

            return TimeSpan.FromSeconds(seconds);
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

    public static string FormatDuration(TimeSpan? duration)
    {
        if (duration is null)
            return "Unknown duration";

        return FormatDurationValue(duration.Value);
    }

    public static string FormatDurationValue(TimeSpan duration) =>
        duration.TotalHours >= 1
            ? $"{(int)duration.TotalHours}:{duration.Minutes:D2}:{duration.Seconds:D2}"
            : $"{duration.Minutes}:{duration.Seconds:D2}";

    public static string FormatDurationOrDash(TimeSpan? duration) =>
        duration is null ? "—" : FormatDurationValue(duration.Value);
}
