using Lafm.Core.Media;
using Lafm.Core.Rename;
using Lafm.Core.Settings;
using Lafm.Core.State;

namespace Lafm.Core.Tests;

public sealed class RenameQueueWorkflowServiceTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;
    private readonly RenameQueueWorkflowService _service = new();

    public RenameQueueWorkflowServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-rename-queue-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _settings = new AppSettings
        {
            PcMoviesPath = _root,
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".srt"]
        };
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void Season_queue_item_uses_stored_episode_renames()
    {
        var seriesRoot = Path.Combine(_root, "series");
        Directory.CreateDirectory(seriesRoot);
        _settings.PcSeriesPath = seriesRoot;

        var season = Path.Combine(seriesRoot, "Show", "Season 01");
        Directory.CreateDirectory(season);
        var episode = Path.Combine(season, "Show - s01e01.mkv");
        File.WriteAllText(episode, "ep");

        var item = new RenameQueueItem
        {
            SourcePath = season,
            ProposedName = "Season 01",
            EpisodeRenames =
            [
                new SeasonEpisodeRename(episode, "Show - s01e01 - Pilot.mkv")
            ]
        };

        var plan = _service.BuildPlanForQueueItem(item, _settings);

        Assert.False(plan.HasConflicts);
        Assert.NotEmpty(plan.Items);
        Assert.Single(item.EpisodeRenames);
        Assert.Equal("Show - s01e01 - Pilot.mkv", item.EpisodeRenames[0].TargetFileName);
    }

    [Fact]
    public void ApplyPending_marks_missing_source_as_failed()
    {
        var item = new RenameQueueItem
        {
            SourcePath = Path.Combine(_root, "missing"),
            ProposedName = "Name"
        };

        var result = _service.ApplyPending([item], _settings);

        Assert.Equal(1, result.FailedCount);
        Assert.Equal(QueueItemStatus.Failed, item.Status);
    }
}
