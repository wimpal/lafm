using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Lafm.Core.Settings;

namespace Lafm.Core.Subtitles;

public sealed class OpenSubtitlesClient
{
    private const string BaseUrl = "https://api.opensubtitles.com/api/v1/";
    private readonly HttpClient _http;

    public OpenSubtitlesClient(HttpClient? httpClient = null)
    {
        _http = httpClient ?? new HttpClient { BaseAddress = new Uri(BaseUrl) };
        if (_http.DefaultRequestHeaders.UserAgent.Count == 0)
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("LAFM/1.0");
        if (!_http.DefaultRequestHeaders.Accept.Any())
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public async Task<IReadOnlyList<SubtitleSearchResult>> SearchByHashAsync(
        string movieHash,
        long movieByteSize,
        AppSettings settings,
        CancellationToken cancellationToken = default)
    {
        var query = BuildLanguageQuery(settings);
        query["moviehash"] = movieHash;
        query["moviebytesize"] = movieByteSize.ToString();

        var response = await GetSubtitlesAsync(query, settings, cancellationToken).ConfigureAwait(false);
        return ParseSearchResults(response, SubtitleMatchKind.Hash);
    }

    public async Task<IReadOnlyList<SubtitleSearchResult>> SearchByMetadataAsync(
        SubtitleSearchContext context,
        AppSettings settings,
        CancellationToken cancellationToken = default)
    {
        var query = BuildLanguageQuery(settings);

        if (context.SeasonNumber is not null && context.EpisodeNumber is not null)
        {
            if (!string.IsNullOrWhiteSpace(context.ShowName))
                query["query"] = context.ShowName;
            query["season_number"] = context.SeasonNumber.Value.ToString();
            query["episode_number"] = context.EpisodeNumber.Value.ToString();
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(context.MovieTitle))
                query["query"] = context.MovieTitle;
            if (context.MovieYear is not null)
                query["year"] = context.MovieYear.Value.ToString();
        }

        var response = await GetSubtitlesAsync(query, settings, cancellationToken).ConfigureAwait(false);
        return ParseSearchResults(response, SubtitleMatchKind.Metadata);
    }

    public async Task<byte[]> DownloadSubtitleFileAsync(
        int fileId,
        AppSettings settings,
        CancellationToken cancellationToken = default)
    {
        EnsureApiKey(settings);

        using var request = CreateRequest(HttpMethod.Post, "download", settings);
        request.Content = JsonContent.Create(new { file_id = fileId });

        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response).ConfigureAwait(false);

        var payload = await response.Content.ReadFromJsonAsync<DownloadResponse>(JsonOptions, cancellationToken)
            .ConfigureAwait(false);
        if (payload?.Link is null)
            throw new InvalidOperationException("OpenSubtitles download response did not include a link.");

        using var downloadRequest = new HttpRequestMessage(HttpMethod.Get, payload.Link);
        ApplyHeaders(downloadRequest, settings);
        using var downloadResponse = await _http.SendAsync(downloadRequest, cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(downloadResponse).ConfigureAwait(false);

        return await downloadResponse.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<SearchResponse> GetSubtitlesAsync(
        Dictionary<string, string> query,
        AppSettings settings,
        CancellationToken cancellationToken)
    {
        EnsureApiKey(settings);

        var queryString = string.Join("&", query.Select(kvp =>
            $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"));
        using var request = CreateRequest(HttpMethod.Get, $"subtitles?{queryString}", settings);
        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response).ConfigureAwait(false);

        var payload = await response.Content.ReadFromJsonAsync<SearchResponse>(JsonOptions, cancellationToken)
            .ConfigureAwait(false);

        return payload ?? new SearchResponse();
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativeUrl, AppSettings settings)
    {
        var request = new HttpRequestMessage(method, relativeUrl);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        ApplyHeaders(request, settings);
        return request;
    }

    private void ApplyHeaders(HttpRequestMessage request, AppSettings settings)
    {
        request.Headers.Remove("Api-Key");
        request.Headers.Add("Api-Key", settings.OpenSubtitlesApiKey);
        if (request.Headers.UserAgent.Count == 0)
            request.Headers.UserAgent.ParseAdd("LAFM/1.0");
    }

    private static Dictionary<string, string> BuildLanguageQuery(AppSettings settings)
    {
        var languages = settings.SubtitleLanguages.Count == 0
            ? "en"
            : string.Join(",", settings.SubtitleLanguages.Select(SubtitleSidecarPathBuilder.NormalizeLanguageCode));
        return new Dictionary<string, string> { ["languages"] = languages };
    }

    private static void EnsureApiKey(AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.OpenSubtitlesApiKey))
            throw new InvalidOperationException("OpenSubtitles API key is not configured in Settings.");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
            return;

        var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        throw OpenSubtitlesException.FromResponse(response.StatusCode, body);
    }

    internal static IReadOnlyList<SubtitleSearchResult> ParseSearchResults(
        SearchResponse response,
        SubtitleMatchKind matchKind)
    {
        var results = new List<SubtitleSearchResult>();
        foreach (var item in response.Data)
        {
            var attrs = item.Attributes;
            if (attrs?.Files is null || attrs.Files.Count == 0)
                continue;

            var file = attrs.Files[0];
            results.Add(new SubtitleSearchResult
            {
                FileId = file.FileId,
                Language = attrs.Language ?? string.Empty,
                MatchKind = matchKind,
                Release = attrs.Release ?? string.Empty,
                DownloadCount = attrs.DownloadCount,
                FromTrusted = attrs.FromTrusted,
                HearingImpaired = attrs.HearingImpaired,
                MachineTranslated = attrs.MachineTranslated,
                AiTranslated = attrs.AiTranslated,
                FileName = file.FileName ?? string.Empty,
                FeatureTitle = attrs.FeatureDetails?.Title ?? string.Empty,
                FeatureYear = attrs.FeatureDetails?.Year
            });
        }

        return results;
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    internal sealed class SearchResponse
    {
        public List<SearchItem> Data { get; set; } = [];
    }

    internal sealed class SearchItem
    {
        public SubtitleAttributes? Attributes { get; set; }
    }

    internal sealed class SubtitleAttributes
    {
        public string? Language { get; set; }
        public string? Release { get; set; }
        public int DownloadCount { get; set; }
        public bool FromTrusted { get; set; }
        public bool HearingImpaired { get; set; }
        public bool MachineTranslated { get; set; }
        public bool AiTranslated { get; set; }
        public FeatureDetails? FeatureDetails { get; set; }
        public List<SubtitleFile> Files { get; set; } = [];
    }

    internal sealed class FeatureDetails
    {
        public string? Title { get; set; }
        public int? Year { get; set; }
    }

    internal sealed class SubtitleFile
    {
        [JsonPropertyName("file_id")]
        public int FileId { get; set; }
        public string? FileName { get; set; }
    }

    internal sealed class DownloadResponse
    {
        public string? Link { get; set; }
        public string? FileName { get; set; }
    }
}
