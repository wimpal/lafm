namespace Lafm.Core.Subtitles;

public enum SubtitleMatchKind
{
    Hash,
    Metadata
}

public sealed class SubtitleSearchResult
{
    public required int FileId { get; init; }
    public required string Language { get; init; }
    public required SubtitleMatchKind MatchKind { get; init; }
    public string Release { get; init; } = string.Empty;
    public int DownloadCount { get; init; }
    public bool FromTrusted { get; init; }
    public bool HearingImpaired { get; init; }
    public bool MachineTranslated { get; init; }
    public bool AiTranslated { get; init; }
    public string FileName { get; init; } = string.Empty;
    public string FeatureTitle { get; init; } = string.Empty;
    public int? FeatureYear { get; init; }

    public string MatchLabel => MatchKind == SubtitleMatchKind.Hash ? "Hash" : "Metadata";
}

public sealed class SubtitleSearchContext
{
    public required string VideoPath { get; init; }
    public string? MovieTitle { get; init; }
    public int? MovieYear { get; init; }
    public string? ShowName { get; init; }
    public int? SeasonNumber { get; init; }
    public int? EpisodeNumber { get; init; }
}

public sealed class SubtitleDownloadResult
{
    public required bool Success { get; init; }
    public string SavedPath { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public bool DurationMismatch { get; init; }
    public TimeSpan? VideoDuration { get; init; }
    public TimeSpan? SubtitleDuration { get; init; }

    public static SubtitleDownloadResult Ok(string savedPath, string message) =>
        new() { Success = true, SavedPath = savedPath, Message = message };

    public static SubtitleDownloadResult Fail(string message) =>
        new() { Success = false, Message = message };
}
