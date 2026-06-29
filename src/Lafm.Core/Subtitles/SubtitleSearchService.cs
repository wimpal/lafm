using Lafm.Core.Settings;

namespace Lafm.Core.Subtitles;

public sealed class SubtitleSearchService
{
    private readonly OpenSubtitlesClient _client;

    public SubtitleSearchService(OpenSubtitlesClient? client = null)
    {
        _client = client ?? new OpenSubtitlesClient();
    }

    public async Task<IReadOnlyList<SubtitleSearchResult>> SearchAsync(
        SubtitleSearchContext context,
        AppSettings settings,
        bool includeMachineTranslated,
        CancellationToken cancellationToken = default)
    {
        var merged = new Dictionary<int, SubtitleSearchResult>();

        try
        {
            var (hash, byteSize) = OpenSubtitlesMovieHash.Compute(context.VideoPath);
            var hashResults = await _client.SearchByHashAsync(hash, byteSize, settings, cancellationToken)
                .ConfigureAwait(false);
            MergeResults(merged, hashResults);
        }
        catch (Exception)
        {
            // Hash search is best-effort; metadata search still runs.
        }

        if (merged.Count < 3)
        {
            var metadataResults = await _client.SearchByMetadataAsync(context, settings, cancellationToken)
                .ConfigureAwait(false);
            MergeResults(merged, metadataResults);
        }

        return RankResults(merged.Values, settings, includeMachineTranslated);
    }

    public static IReadOnlyList<SubtitleSearchResult> RankResults(
        IEnumerable<SubtitleSearchResult> results,
        AppSettings settings,
        bool includeMachineTranslated)
    {
        var languageOrder = settings.SubtitleLanguages
            .Select(SubtitleSidecarPathBuilder.NormalizeLanguageCode)
            .Select((lang, index) => (lang, index))
            .ToDictionary(x => x.lang, x => x.index, StringComparer.OrdinalIgnoreCase);

        return results
            .Where(r => includeMachineTranslated || (!r.MachineTranslated && !r.AiTranslated))
            .OrderByDescending(r => r.MatchKind == SubtitleMatchKind.Hash)
            .ThenByDescending(r => r.FromTrusted)
            .ThenByDescending(r => r.DownloadCount)
            .ThenBy(r => LanguageRank(r.Language, languageOrder))
            .ThenBy(r => r.HearingImpaired)
            .ToList();
    }

    private static int LanguageRank(string language, IReadOnlyDictionary<string, int> languageOrder)
    {
        var normalized = SubtitleSidecarPathBuilder.NormalizeLanguageCode(language);
        return languageOrder.TryGetValue(normalized, out var rank) ? rank : int.MaxValue;
    }

    private static void MergeResults(
        Dictionary<int, SubtitleSearchResult> merged,
        IEnumerable<SubtitleSearchResult> results)
    {
        foreach (var result in results)
        {
            if (!merged.TryGetValue(result.FileId, out var existing))
            {
                merged[result.FileId] = result;
                continue;
            }

            if (result.MatchKind == SubtitleMatchKind.Hash && existing.MatchKind != SubtitleMatchKind.Hash)
                merged[result.FileId] = result;
        }
    }
}
