using Lafm.Core.Activity;
using Lafm.Core.State;

namespace Lafm.Core.Tests;

public class ActivityLogServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "lafm-activity-test-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private ActivityLogService CreateService() =>
        new(new ActivityLogStore(Path.Combine(_root, "activity.jsonl")));

    [Fact]
    public void Append_and_load_round_trips_entries()
    {
        var service = CreateService();
        service.Append(new ActivityLogEntry
        {
            Category = ActivityCategory.Rename,
            Level = ActivityLevel.Info,
            Message = "Renamed movie",
            Path = @"c:\media\movie"
        });

        var entries = service.GetEntries();
        Assert.Single(entries);
        Assert.Equal("Renamed movie", entries[0].Message);
        Assert.Equal(ActivityCategory.Rename, entries[0].Category);
    }

    [Fact]
    public void Filter_matches_message_detail_and_path()
    {
        var service = CreateService();
        service.Append(new ActivityLogEntry
        {
            Category = ActivityCategory.Copy,
            Level = ActivityLevel.Info,
            Message = "Copied folder",
            Path = @"c:\media\movie"
        });
        service.Append(new ActivityLogEntry
        {
            Category = ActivityCategory.Subtitle,
            Level = ActivityLevel.Warning,
            Message = "Duration mismatch",
            Detail = "Video was longer than subtitle"
        });

        Assert.Single(service.Filter("movie", category: null));
        Assert.Single(service.Filter(null, ActivityCategory.Subtitle));
        Assert.Single(service.Filter("longer", category: null));
    }

    [Fact]
    public void Trim_keeps_last_max_entries()
    {
        var path = Path.Combine(_root, "trim.jsonl");
        var store = new ActivityLogStore(path);
        var service = new ActivityLogService(store);

        for (var i = 0; i < ActivityLogService.MaxEntries + 5; i++)
        {
            service.Append(new ActivityLogEntry
            {
                Timestamp = DateTime.UtcNow.AddMinutes(i),
                Category = ActivityCategory.General,
                Level = ActivityLevel.Info,
                Message = $"Entry {i}"
            });
        }

        var entries = service.GetEntries();
        Assert.Equal(ActivityLogService.MaxEntries, entries.Count);
        Assert.Equal("Entry 5", entries.MinBy(e => e.Timestamp)!.Message);
        Assert.Equal($"Entry {ActivityLogService.MaxEntries + 4}", entries.MaxBy(e => e.Timestamp)!.Message);
    }

    [Fact]
    public void Export_text_and_json_include_entries()
    {
        var service = CreateService();
        service.Append(new ActivityLogEntry
        {
            Category = ActivityCategory.Undo,
            Level = ActivityLevel.Info,
            Message = "Undo completed"
        });

        var entries = service.GetEntries();
        Assert.Contains("Undo completed", service.ExportText(entries));
        Assert.Contains("\"category\": \"undo\"", service.ExportJson(entries), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Load_skips_corrupt_lines()
    {
        var path = Path.Combine(_root, "corrupt.jsonl");
        Directory.CreateDirectory(_root);
        File.WriteAllLines(path,
        [
            """{"timestamp":"2026-01-01T00:00:00Z","category":"rename","level":"info","message":"OK"}""",
            "not-json",
            """{"timestamp":"2026-01-02T00:00:00Z","category":"copy","level":"info","message":"Also OK"}"""
        ]);

        var service = new ActivityLogService(new ActivityLogStore(path));
        var entries = service.GetEntries();
        Assert.Equal(2, entries.Count);
    }

    [Fact]
    public void MigrateFromCopyHistoryIfNeeded_seeds_when_log_missing()
    {
        var service = CreateService();
        var copyHistory = new List<CopyHistoryEntry>
        {
            new()
            {
                SourcePath = @"c:\media\movie",
                DestinationPath = @"\\nas\movies\movie",
                Success = true,
                FinishedAt = DateTime.UtcNow,
                AverageMegabytesPerSecond = 42.5
            }
        };

        service.MigrateFromCopyHistoryIfNeeded(copyHistory);

        var entries = service.GetEntries();
        Assert.Single(entries);
        Assert.Equal(ActivityCategory.Copy, entries[0].Category);
        Assert.Contains("movie", entries[0].Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MigrateFromCopyHistoryIfNeeded_does_not_run_when_log_exists()
    {
        var service = CreateService();
        service.Append(new ActivityLogEntry
        {
            Category = ActivityCategory.General,
            Level = ActivityLevel.Info,
            Message = "Existing"
        });

        service.MigrateFromCopyHistoryIfNeeded(
        [
            new CopyHistoryEntry
            {
                SourcePath = @"c:\media\other",
                Success = true,
                FinishedAt = DateTime.UtcNow
            }
        ]);

        Assert.Single(service.GetEntries());
        Assert.Equal("Existing", service.GetEntries()[0].Message);
    }

    [Fact]
    public void Clear_removes_all_entries()
    {
        var service = CreateService();
        service.Append(new ActivityLogEntry
        {
            Category = ActivityCategory.General,
            Level = ActivityLevel.Info,
            Message = "One"
        });

        service.Clear();
        Assert.Empty(service.GetEntries());
    }
}
