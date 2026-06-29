using System.IO.Compression;
using System.Text;
using Lafm.Core.Settings;

namespace Lafm.Core.Subtitles;

public sealed class SubtitleDownloadService
{
    private readonly OpenSubtitlesClient _client;
    private readonly SubtitleContentCache? _cache;

    public SubtitleDownloadService(OpenSubtitlesClient? client = null, SubtitleContentCache? cache = null)
    {
        _client = client ?? new OpenSubtitlesClient();
        _cache = cache;
    }

    public async Task<SubtitleDownloadResult> DownloadAndSaveAsync(
        SubtitleSearchResult selection,
        string videoPath,
        AppSettings settings,
        bool allowDurationMismatch,
        CancellationToken cancellationToken = default)
    {
        var sidecarPath = SubtitleSidecarPathBuilder.Build(videoPath, selection.Language);

        try
        {
            var bytes = await GetSubtitleBytesAsync(selection.FileId, settings, cancellationToken)
                .ConfigureAwait(false);
            var text = DecodeSubtitleContent(bytes);

            var videoDuration = await VideoDurationProbe.TryGetDurationAsync(videoPath, cancellationToken)
                .ConfigureAwait(false);
            var subtitleDuration = SrtDurationParser.TryGetLastCueEnd(text);
            var mismatch = SrtDurationParser.IsDurationMismatch(
                videoDuration,
                subtitleDuration,
                settings.SubtitleDurationWarnMinutes);

            if (mismatch && !allowDurationMismatch)
            {
                return new SubtitleDownloadResult
                {
                    Success = false,
                    DurationMismatch = true,
                    VideoDuration = videoDuration,
                    SubtitleDuration = subtitleDuration,
                    Message = BuildDurationMismatchMessage(videoDuration, subtitleDuration)
                };
            }

            await File.WriteAllTextAsync(sidecarPath, text, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
            return SubtitleDownloadResult.Ok(
                sidecarPath,
                mismatch
                    ? $"{BuildDurationMismatchMessage(videoDuration, subtitleDuration)} Saved anyway."
                    : $"Saved subtitle to {Path.GetFileName(sidecarPath)}.");
        }
        catch (OpenSubtitlesException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return SubtitleDownloadResult.Fail(ex.Message);
        }
    }

    public static string DecodeSubtitleContent(byte[] bytes)
    {
        if (bytes.Length >= 2 && bytes[0] == 0x1F && bytes[1] == 0x8B)
        {
            using var input = new MemoryStream(bytes);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        return Encoding.UTF8.GetString(bytes);
    }

    private async Task<byte[]> GetSubtitleBytesAsync(
        int fileId,
        AppSettings settings,
        CancellationToken cancellationToken)
    {
        if (_cache?.TryGet(fileId, out var cached) == true)
            return cached;

        var bytes = await _client.DownloadSubtitleFileAsync(fileId, settings, cancellationToken)
            .ConfigureAwait(false);
        _cache?.Set(fileId, bytes);
        return bytes;
    }

    private static string BuildDurationMismatchMessage(TimeSpan? videoDuration, TimeSpan? subtitleDuration)
    {
        var videoLabel = VideoDurationProbe.FormatDuration(videoDuration);
        var subtitleLabel = VideoDurationProbe.FormatDuration(subtitleDuration);
        return $"Subtitle duration ({subtitleLabel}) differs from video ({videoLabel}).";
    }
}
