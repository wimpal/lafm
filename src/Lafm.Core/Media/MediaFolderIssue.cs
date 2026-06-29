namespace Lafm.Core.Media;

[Flags]
public enum MediaFolderIssue
{
    None = 0,
    MissingYear = 1 << 0,
    MissingSubtitles = 1 << 1,
    MisplacedSubtitles = 1 << 2,
    LooseMovie = 1 << 3
}
