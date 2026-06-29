using Lafm.Core.Media;
using Lafm.Core.Rename;
using Lafm.Core.Settings;
using Lafm.Core.State;

namespace Lafm.App.Services;

public sealed class RenameWorkflowCoordinator
{
    private readonly RenameWorkflowService _renameWorkflow = new();
    private readonly RenameQueueWorkflowService _renameQueueWorkflow = new();
    private readonly PreApplyHealthChecklistService _healthChecklistService = new();

    public RenameWorkflowService RenameWorkflow => _renameWorkflow;
    public RenameQueueWorkflowService RenameQueueWorkflow => _renameQueueWorkflow;
    public PreApplyHealthChecklistService HealthChecklistService => _healthChecklistService;

    public RenamePlan PlanMovieRename(string path, string name, AppSettings settings) =>
        _renameWorkflow.PlanMovieRename(path, name, settings);

    public RenamePlan PlanSeasonRename(string path, string? seasonName, IReadOnlyList<SeasonEpisodeRename> episodes, AppSettings settings) =>
        _renameWorkflow.PlanSeasonRename(path, seasonName, episodes, settings);

    public RenamePlan PlanMovieCollectionRename(string path, string? folderName, IReadOnlyList<SeasonEpisodeRename> movies, AppSettings settings) =>
        _renameWorkflow.PlanMovieCollectionRename(path, folderName, movies, settings);

    public RenamePlan PlanLooseMovieWrapToFolder(string videoPath, AppSettings settings) =>
        _renameWorkflow.PlanLooseMovieWrapToFolder(videoPath, settings);

    public RenamePlan PlanLooseMovieWrapToFolder(IReadOnlyList<string> videoPaths, AppSettings settings) =>
        _renameWorkflow.PlanLooseMovieWrapToFolder(videoPaths, settings);

    public RenamePlan PlanShowFolderRename(string path, string name) =>
        _renameWorkflow.PlanShowFolderRename(path, name);

    public RenameResult ExecutePlan(RenamePlan plan) => _renameWorkflow.ExecutePlan(plan);

    public RenameQueueApplyResult ApplyRenameQueue(IReadOnlyList<RenameQueueItem> queue, AppSettings settings) =>
        _renameQueueWorkflow.ApplyPending(queue, settings);

    public RenameQueueItem CreateQueueItem(
        string sourcePath,
        string proposedName,
        RenamePlan? plan,
        IReadOnlyList<SeasonEpisodeRename> episodeRenames) =>
        new()
        {
            SourcePath = sourcePath,
            ProposedName = proposedName,
            PlannedItems = plan?.Items ?? [],
            EpisodeRenames = episodeRenames.ToList()
        };

    public PreApplyHealthChecklist BuildMovieChecklist(
        string folderPath,
        bool missingYear,
        bool missingSubtitles,
        bool missingSubtitlesIgnored,
        bool misplacedSubtitles,
        AppSettings settings) =>
        _healthChecklistService.BuildForMovie(
            folderPath,
            missingYear,
            missingSubtitles,
            missingSubtitlesIgnored,
            misplacedSubtitles,
            settings);

    public PreApplyHealthChecklist BuildSeasonChecklist(
        IReadOnlyList<(bool MissingSubtitles, bool MissingSubtitlesIgnored, bool MisplacedSubtitles)> episodeStates,
        AppSettings settings) =>
        _healthChecklistService.BuildForSeason(episodeStates, settings);
}
