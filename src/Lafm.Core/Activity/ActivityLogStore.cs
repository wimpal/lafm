using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lafm.Core.Activity;

public sealed class ActivityLogStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public string LogFilePath { get; }

    public ActivityLogStore(string? logFilePath = null)
    {
        LogFilePath = logFilePath
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Lafm",
                "activity.jsonl");
    }

    public bool Exists() => File.Exists(LogFilePath);

    public List<ActivityLogEntry> Load()
    {
        if (!File.Exists(LogFilePath))
            return [];

        var entries = new List<ActivityLogEntry>();
        foreach (var line in File.ReadLines(LogFilePath))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            try
            {
                var entry = JsonSerializer.Deserialize<ActivityLogEntry>(line, JsonOptions);
                if (entry is not null)
                    entries.Add(entry);
            }
            catch
            {
                // Skip corrupt lines.
            }
        }

        return entries;
    }

    public void Save(IReadOnlyList<ActivityLogEntry> entries)
    {
        var dir = Path.GetDirectoryName(LogFilePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        using var writer = new StreamWriter(LogFilePath, append: false);
        foreach (var entry in entries)
        {
            var json = JsonSerializer.Serialize(entry, JsonOptions);
            writer.WriteLine(json);
        }
    }
}
