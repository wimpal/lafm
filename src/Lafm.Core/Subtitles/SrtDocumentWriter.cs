using System.Text;

namespace Lafm.Core.Subtitles;

public static class SrtDocumentWriter
{
    public static string Write(IReadOnlyList<SubtitleCue> cues)
    {
        var sb = new StringBuilder();

        for (var i = 0; i < cues.Count; i++)
        {
            if (i > 0)
                sb.Append("\r\n");

            var cue = cues[i];
            sb.Append(cue.OriginalIndex ?? (i + 1).ToString());
            sb.Append("\r\n");
            sb.Append(SrtTimestamp.Format(cue.Start));
            sb.Append(" --> ");
            sb.Append(SrtTimestamp.Format(cue.End));
            sb.Append("\r\n");
            sb.Append(cue.Text);
            sb.Append("\r\n");
        }

        return sb.ToString();
    }
}
