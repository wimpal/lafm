using CommunityToolkit.Mvvm.ComponentModel;
using Lafm.Core.Subtitles;

namespace Lafm.App.ViewModels;

public sealed partial class SubtitlePickRowViewModel : ObservableObject
{
    public SubtitleSearchResult Result { get; }

    public string Language => Result.Language;
    public string MatchLabel => Result.MatchLabel;
    public string Release => Result.Release;
    public int DownloadCount => Result.DownloadCount;
    public bool FromTrusted => Result.FromTrusted;
    public bool HearingImpaired => Result.HearingImpaired;

    public string VideoDuration { get; }

    [ObservableProperty]
    private string _subtitleDuration = "—";

    public bool IsDurationKnown => SubtitleDuration is not ("—" or "…");

    public SubtitlePickRowViewModel(SubtitleSearchResult result, string videoDuration)
    {
        Result = result;
        VideoDuration = videoDuration;
    }

    public void SetSubtitleDurationPending() => SubtitleDuration = "…";

    public void SetSubtitleDurationUnavailable() => SubtitleDuration = "—";

    public void SetSubtitleDuration(TimeSpan? duration) =>
        SubtitleDuration = VideoDurationProbe.FormatDurationOrDash(duration);
}
