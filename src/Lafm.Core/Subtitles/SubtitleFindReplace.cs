namespace Lafm.Core.Subtitles;

public readonly record struct FindResult(int CueIndex, int CharIndex, int Length);

public static class SubtitleFindReplace
{
    public static FindResult? FindNext(
        IReadOnlyList<SubtitleCue> cues,
        string searchText,
        bool matchCase,
        int startCueIndex = 0,
        int startCharIndex = 0)
    {
        if (string.IsNullOrEmpty(searchText) || cues.Count == 0)
            return null;

        var comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

        for (var i = 0; i < cues.Count; i++)
        {
            var cueIndex = (startCueIndex + i) % cues.Count;
            var text = cues[cueIndex].Text;
            var searchFrom = (i == 0) ? startCharIndex : 0;

            if (searchFrom >= text.Length)
                continue;

            var pos = text.IndexOf(searchText, searchFrom, comparison);
            if (pos >= 0)
                return new FindResult(cueIndex, pos, searchText.Length);
        }

        return null;
    }

    public static int ReplaceAll(
        IReadOnlyList<SubtitleCue> cues,
        string searchText,
        string replacement,
        bool matchCase)
    {
        if (string.IsNullOrEmpty(searchText) || cues.Count == 0)
            return 0;

        var comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var count = 0;

        foreach (var cue in cues)
        {
            var newText = Replace(cue.Text, searchText, replacement, comparison);
            if (!string.Equals(newText, cue.Text, StringComparison.Ordinal))
            {
                var occurrences = CountOccurrences(cue.Text, searchText, comparison);
                count += occurrences;
                cue.Text = newText;
            }
        }

        return count;
    }

    public static void ReplaceSingle(SubtitleCue cue, int charIndex, int length, string replacement)
    {
        cue.Text = string.Concat(cue.Text.AsSpan(0, charIndex), replacement, cue.Text.AsSpan(charIndex + length));
    }

    private static string Replace(string text, string search, string replacement, StringComparison comparison)
    {
        var sb = new System.Text.StringBuilder();
        var pos = 0;
        while (pos < text.Length)
        {
            var found = text.IndexOf(search, pos, comparison);
            if (found < 0)
            {
                sb.Append(text, pos, text.Length - pos);
                break;
            }
            sb.Append(text, pos, found - pos);
            sb.Append(replacement);
            pos = found + search.Length;
        }
        return sb.ToString();
    }

    private static int CountOccurrences(string text, string search, StringComparison comparison)
    {
        var count = 0;
        var pos = 0;
        while (pos < text.Length)
        {
            var found = text.IndexOf(search, pos, comparison);
            if (found < 0) break;
            count++;
            pos = found + search.Length;
        }
        return count;
    }
}
