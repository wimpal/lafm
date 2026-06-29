using Lafm.Core.State;

namespace Lafm.Core.Tests;

public class AppStateStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "lafm-state-test-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void Save_and_load_round_trips_session_state()
    {
        var path = Path.Combine(_root, "state.json");
        var store = new AppStateStore(path);
        var state = new AppSessionState
        {
            StagedCopyFolders = [@"c:\media\movie"],
            LastPcSelectedPath = @"c:\media",
            ScheduledCopyAtLocal = DateTime.Today.AddHours(2)
        };
        state.NasParentOverridesBySource[@"c:\media\movie"] = @"\\nas\movies";

        store.Save(state);
        var loaded = store.Load();

        Assert.Single(loaded.StagedCopyFolders);
        Assert.Equal(@"c:\media", loaded.LastPcSelectedPath);
        Assert.Equal(@"\\nas\movies", loaded.NasParentOverridesBySource[@"c:\media\movie"]);
        Assert.NotNull(loaded.ScheduledCopyAtLocal);
    }

    [Fact]
    public void Save_and_load_round_trips_rename_and_transfer_queues()
    {
        var path = Path.Combine(_root, "state.json");
        var store = new AppStateStore(path);
        var state = new AppSessionState
        {
            ScheduledCopyAtLocal = DateTime.Today.AddHours(3),
            RenameQueue =
            [
                new RenameQueueItem
                {
                    SourcePath = @"c:\media\season",
                    ProposedName = "Season 01",
                    EpisodeRenames = [new Lafm.Core.Rename.SeasonEpisodeRename(@"c:\media\season\ep.mkv", "Show - s01e01.mkv")]
                }
            ],
            TransferQueue =
            [
                new TransferQueueItem { SourcePath = @"c:\media\movie", Status = QueueItemStatus.Pending }
            ]
        };

        store.Save(state);
        var loaded = store.Load();

        Assert.NotNull(loaded.ScheduledCopyAtLocal);
        Assert.Single(loaded.RenameQueue);
        Assert.Single(loaded.RenameQueue[0].EpisodeRenames);
        Assert.Single(loaded.TransferQueue);
    }

    [Fact]
    public void Load_returns_empty_state_for_missing_file()
    {
        var store = new AppStateStore(Path.Combine(_root, "missing.json"));
        var state = store.Load();
        Assert.Empty(state.StagedCopyFolders);
    }
}
