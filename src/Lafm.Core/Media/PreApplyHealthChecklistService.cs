using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.Core.Media;

public enum PreApplyHealthActionKind
{
    FixMissingYear,
    RelocateSubtitles,
    DownloadSubtitles,
    IgnoreMissingSubtitles
}

public sealed class PreApplyHealthAction
{
    public required PreApplyHealthActionKind Kind { get; init; }
    public required string Label { get; init; }
    public string Description { get; init; } = string.Empty;
    public bool IsSelected { get; set; }
    public bool IsEnabled { get; init; } = true;
}

public sealed class PreApplyHealthChecklist
{
    public List<PreApplyHealthAction> Actions { get; init; } = [];
    public bool HasFixableIssues => Actions.Any(a => a.IsEnabled);
}

public sealed class PreApplyHealthChecklistService
{
    public PreApplyHealthChecklist BuildForMovie(
        string folderPath,
        bool missingYear,
        bool missingSubtitles,
        bool missingSubtitlesIgnored,
        bool misplacedSubtitles,
        AppSettings settings)
    {
        var checklist = new PreApplyHealthChecklist();
        if (missingYear)
        {
            checklist.Actions.Add(new PreApplyHealthAction
            {
                Kind = PreApplyHealthActionKind.FixMissingYear,
                Label = "Fix missing year before rename",
                Description = "Set the year from tokens or enter it manually.",
                IsEnabled = false
            });
        }

        if (misplacedSubtitles)
        {
            checklist.Actions.Add(new PreApplyHealthAction
            {
                Kind = PreApplyHealthActionKind.RelocateSubtitles,
                Label = "Relocate misplaced subtitles",
                Description = "Move subtitle files from subfolders next to the video.",
                IsSelected = true
            });
        }

        if (missingSubtitles && !missingSubtitlesIgnored)
        {
            checklist.Actions.Add(new PreApplyHealthAction
            {
                Kind = PreApplyHealthActionKind.DownloadSubtitles,
                Label = "Download missing subtitles",
                Description = "Search OpenSubtitles after rename completes.",
                IsEnabled = string.IsNullOrWhiteSpace(settings.OpenSubtitlesApiKey) is false
            });
        }

        if (missingSubtitles)
        {
            checklist.Actions.Add(new PreApplyHealthAction
            {
                Kind = PreApplyHealthActionKind.IgnoreMissingSubtitles,
                Label = "Ignore missing subtitles for this title",
                Description = "Stop warning about missing subtitles for this video.",
                IsSelected = true
            });
        }

        return checklist;
    }

    public PreApplyHealthChecklist BuildForSeason(
        IReadOnlyList<(bool MissingSubtitles, bool MissingSubtitlesIgnored, bool MisplacedSubtitles)> episodeStates,
        AppSettings settings)
    {
        var checklist = new PreApplyHealthChecklist();
        if (episodeStates.Any(e => e.MisplacedSubtitles))
        {
            checklist.Actions.Add(new PreApplyHealthAction
            {
                Kind = PreApplyHealthActionKind.RelocateSubtitles,
                Label = "Relocate misplaced subtitles",
                Description = "Move subtitle files from subfolders next to episode videos.",
                IsSelected = true
            });
        }

        if (episodeStates.Any(e => e.MissingSubtitles && !e.MissingSubtitlesIgnored))
        {
            checklist.Actions.Add(new PreApplyHealthAction
            {
                Kind = PreApplyHealthActionKind.DownloadSubtitles,
                Label = "Flag episodes missing subtitles",
                Description = "You can download subtitles after rename from the episode list.",
                IsEnabled = string.IsNullOrWhiteSpace(settings.OpenSubtitlesApiKey) is false
            });
        }

        return checklist;
    }
}
