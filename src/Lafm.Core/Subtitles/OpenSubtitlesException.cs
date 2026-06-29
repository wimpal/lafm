using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lafm.Core.Subtitles;

public sealed class OpenSubtitlesException : Exception
{
    public HttpStatusCode StatusCode { get; }
    public bool IsQuotaExceeded { get; }

    public OpenSubtitlesException(HttpStatusCode statusCode, string message, bool isQuotaExceeded)
        : base(message)
    {
        StatusCode = statusCode;
        IsQuotaExceeded = isQuotaExceeded;
    }

    public static OpenSubtitlesException FromResponse(HttpStatusCode statusCode, string body)
    {
        var isQuota = (int)statusCode == 406 || body.Contains("quota", StringComparison.OrdinalIgnoreCase);
        var message = isQuota
            ? FormatQuotaMessage(body)
            : $"OpenSubtitles request failed ({(int)statusCode}): {TrimBody(body)}";

        return new OpenSubtitlesException(statusCode, message, isQuota);
    }

    internal static string FormatQuotaMessage(string body)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<QuotaResponse>(body, JsonOptions);
            if (!string.IsNullOrWhiteSpace(payload?.Message))
            {
                var text = payload.Message.Trim();
                if (!string.IsNullOrWhiteSpace(payload.ResetTimeUtc))
                    return $"{text} Quota resets at {payload.ResetTimeUtc} UTC.";

                return text;
            }
        }
        catch (JsonException)
        {
            // Fall back to raw body below.
        }

        return "OpenSubtitles download quota reached (typically 5 subtitles per 24 hours). Try again later.";
    }

    private static string TrimBody(string body) =>
        body.Length <= 240 ? body : body[..240] + "…";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private sealed class QuotaResponse
    {
        public string? Message { get; set; }

        [JsonPropertyName("reset_time_utc")]
        public string? ResetTimeUtc { get; set; }
    }
}
