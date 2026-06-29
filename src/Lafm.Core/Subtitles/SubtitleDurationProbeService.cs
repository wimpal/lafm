using Lafm.Core.Settings;

namespace Lafm.Core.Subtitles;

public sealed class SubtitleDurationProbeService
{
    private readonly OpenSubtitlesClient _client;

    public SubtitleDurationProbeService(OpenSubtitlesClient? client = null)
    {
        _client = client ?? new OpenSubtitlesClient();
    }

    public async Task<TimeSpan?> ProbeSingleAsync(
        SubtitleSearchResult result,
        AppSettings settings,
        SubtitleContentCache cache,
        CancellationToken cancellationToken = default) =>
        await ProbeSingleAsync(result.FileId, settings, cache, cancellationToken).ConfigureAwait(false);

    private async Task<TimeSpan?> ProbeSingleAsync(
        int fileId,
        AppSettings settings,
        SubtitleContentCache cache,
        CancellationToken cancellationToken)
    {
        byte[] bytes;
        if (!cache.TryGet(fileId, out var cached))
        {
            bytes = await _client.DownloadSubtitleFileAsync(fileId, settings, cancellationToken)
                .ConfigureAwait(false);
            cache.Set(fileId, bytes);
        }
        else
        {
            bytes = cached;
        }

        var text = SubtitleDownloadService.DecodeSubtitleContent(bytes);
        return SrtDurationParser.TryGetLastCueEnd(text);
    }
}
