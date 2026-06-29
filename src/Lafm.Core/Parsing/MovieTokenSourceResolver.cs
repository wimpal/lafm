namespace Lafm.Core.Parsing;

public static class MovieTokenSourceResolver
{
    public static string Resolve(string folderPath, string videoPath)
    {
        var folderStem = Path.GetFileName(folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var videoStem = Path.GetFileNameWithoutExtension(videoPath);

        if (string.Equals(folderStem, videoStem, StringComparison.OrdinalIgnoreCase))
            return videoStem;

        if (ShouldPreferFolderStem(folderStem, videoStem))
            return folderStem;

        return videoStem;
    }

    private static bool ShouldPreferFolderStem(string folderStem, string videoStem)
    {
        if (folderStem.Contains(' ') && !videoStem.Contains(' '))
            return true;

        var folderTitle = FilenameTokenizer.GetTitleFromTokens(FilenameTokenizer.Tokenize(folderStem));
        var videoTitle = FilenameTokenizer.GetTitleFromTokens(FilenameTokenizer.Tokenize(videoStem));

        if (folderTitle.Contains(' ') && !videoTitle.Contains(' '))
            return true;

        var folderWords = CountTitleWords(folderTitle);
        var videoWords = CountTitleWords(videoTitle);

        if (folderWords >= 2 && videoWords <= 1
            && FilenameTokenizer.GetYearFromTokens(FilenameTokenizer.Tokenize(folderStem)) is not null)
        {
            return true;
        }

        return false;
    }

    private static int CountTitleWords(string title) =>
        title.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length;
}
