namespace Lafm.Core.Subtitles;

public sealed class SubtitleCue
{
    public string? OriginalIndex { get; }
    public TimeSpan Start { get; }
    public TimeSpan End { get; }
    public string Text { get; set; }

    public SubtitleCue(string? originalIndex, TimeSpan start, TimeSpan end, string text)
    {
        OriginalIndex = originalIndex;
        Start = start;
        End = end;
        Text = text;
    }
}
