using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class OpenSubtitlesExceptionTests
{
    [Fact]
    public void FromResponse_formats_quota_message()
    {
        const string body = """
            {
              "message": "You have downloaded your allowed 5 subtitles for 24h.",
              "reset_time_utc": "2026-06-16T23:59:58.000Z"
            }
            """;

        var ex = OpenSubtitlesException.FromResponse(System.Net.HttpStatusCode.NotAcceptable, body);

        Assert.True(ex.IsQuotaExceeded);
        Assert.Contains("5 subtitles", ex.Message);
        Assert.Contains("2026-06-16T23:59:58.000Z", ex.Message);
    }
}
