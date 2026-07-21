using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Lafm.Core.State;

namespace Lafm.Core.Activity;

public sealed class ActivityLogService
{
    public const int MaxEntries = 2000;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly ActivityLogStore _store;
    private readonly object _lock = new();
    private List<ActivityLogEntry>? _cache;

    public ActivityLogService(ActivityLogStore? store = null) =>
        _store = store ?? new ActivityLogStore();

    public void Append(ActivityLogEntry entry)
    {
        lock (_lock)
        {
            EnsureLoaded();
            _cache!.Add(entry);
            TrimIfNeeded();
            _store.Save(_cache);
        }
    }

    public IReadOnlyList<ActivityLogEntry> GetEntries()
    {
        lock (_lock)
        {
            EnsureLoaded();
            return _cache!.ToList();
        }
    }

    public IReadOnlyList<ActivityLogEntry> Filter(string? search, ActivityCategory? category)
    {
        var entries = GetEntries();
        IEnumerable<ActivityLogEntry> query = entries;

        if (category is not null)
            query = query.Where(e => e.Category == category.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(e =>
                e.Message.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (e.Detail?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (e.Path?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return query.OrderByDescending(e => e.Timestamp).ToList();
    }

    public void Clear()
    {
        lock (_lock)
        {
            _cache = [];
            _store.Save(_cache);
        }
    }

    public string ExportText(IEnumerable<ActivityLogEntry> entries)
    {
        var builder = new StringBuilder();
        foreach (var entry in entries.OrderByDescending(e => e.Timestamp))
        {
            builder.Append(entry.Timestamp.ToLocalTime().ToString("g"));
            builder.Append(" | ");
            builder.Append(entry.Category);
            builder.Append(" | ");
            builder.Append(entry.Level);
            builder.Append(" | ");
            builder.Append(entry.Message);
            if (!string.IsNullOrWhiteSpace(entry.Path))
            {
                builder.Append(" | ");
                builder.Append(entry.Path);
            }

            if (!string.IsNullOrWhiteSpace(entry.Detail))
            {
                builder.AppendLine();
                builder.Append("  ");
                builder.Append(entry.Detail);
            }

            builder.AppendLine();
        }

        return builder.ToString();
    }

    public string ExportJson(IEnumerable<ActivityLogEntry> entries) =>
        JsonSerializer.Serialize(entries.OrderByDescending(e => e.Timestamp).ToList(), JsonOptions);

    public void MigrateFromCopyHistoryIfNeeded(IReadOnlyList<CopyHistoryEntry> copyHistory)
    {
        if (_store.Exists() || copyHistory.Count == 0)
            return;

        lock (_lock)
        {
            if (_store.Exists())
                return;

            EnsureLoaded();
            foreach (var item in copyHistory.OrderBy(h => h.FinishedAt))
            {
                _cache!.Add(new ActivityLogEntry
                {
                    Timestamp = item.FinishedAt,
                    Category = ActivityCategory.Copy,
                    Level = item.Success ? ActivityLevel.Info : ActivityLevel.Error,
                    Message = item.Success
                        ? $"Copied {Path.GetFileName(item.SourcePath)} ({item.AverageMegabytesPerSecond:F1} MB/s)"
                        : $"Copy failed: {Path.GetFileName(item.SourcePath)}",
                    Detail = string.IsNullOrWhiteSpace(item.DiagnosticHint) ? item.Error : item.DiagnosticHint,
                    Path = item.SourcePath
                });
            }

            TrimIfNeeded();
            _store.Save(_cache!);
        }
    }

    private void EnsureLoaded()
    {
        _cache ??= _store.Load();
    }

    private void TrimIfNeeded()
    {
        if (_cache!.Count <= MaxEntries)
            return;

        _cache = _cache
            .OrderBy(e => e.Timestamp)
            .Skip(_cache.Count - MaxEntries)
            .ToList();
    }
}
