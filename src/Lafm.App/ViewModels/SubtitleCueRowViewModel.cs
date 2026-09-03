using CommunityToolkit.Mvvm.ComponentModel;
using Lafm.Core.Subtitles;

namespace Lafm.App.ViewModels;

public sealed partial class SubtitleCueRowViewModel : ObservableObject
{
    public SubtitleCue Cue { get; }
    public string Index => Cue.OriginalIndex ?? string.Empty;
    public string Start => SrtTimestamp.Format(Cue.Start);
    public string End => SrtTimestamp.Format(Cue.End);

    [ObservableProperty]
    private string _text;

    public SubtitleCueRowViewModel(SubtitleCue cue)
    {
        Cue = cue;
        _text = cue.Text;
    }

    partial void OnTextChanged(string value)
    {
        Cue.Text = value;
    }
}
