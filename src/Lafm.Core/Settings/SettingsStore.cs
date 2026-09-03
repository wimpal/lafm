using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lafm.Core.Settings;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public string SettingsFilePath { get; }

    public SettingsStore(string? settingsFilePath = null)
    {
        SettingsFilePath = settingsFilePath
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Lafm",
                "settings.json");
    }

    public AppSettings Load()
    {
        if (!File.Exists(SettingsFilePath))
            return AppSettings.CreateDefault();

        try
        {
            var json = File.ReadAllText(SettingsFilePath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? AppSettings.CreateDefault();
        }
        catch
        {
            return AppSettings.CreateDefault();
        }
    }

    public void Save(AppSettings settings)
    {
        var dir = Path.GetDirectoryName(SettingsFilePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(SettingsFilePath, json);
    }

    public IReadOnlyList<string> ValidatePaths(AppSettings settings)
    {
        var warnings = new List<string>();
        foreach (var (label, path) in new[]
        {
            ("PC Movies", settings.PcMoviesPath),
            ("PC Documentaries", settings.PcDocumentariesPath),
            ("PC Series", settings.PcSeriesPath),
            ("PC Books", settings.PcBooksPath),
            ("NAS Movies", settings.NasMoviesPath),
            ("NAS Documentaries", settings.NasDocumentariesPath),
            ("NAS Shows", settings.NasShowsPath),
            ("NAS Books", settings.NasBooksPath)
        })
        {
            if (string.IsNullOrWhiteSpace(path))
                warnings.Add($"{label} path is empty.");
            else if (!Directory.Exists(path))
                warnings.Add($"{label} path does not exist: {path}");
        }

        return warnings;
    }
}
