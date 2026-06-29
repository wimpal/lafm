using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lafm.Core.State;

public sealed class AppStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public string StateFilePath { get; }

    public AppStateStore(string? stateFilePath = null)
    {
        StateFilePath = stateFilePath
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Lafm",
                "state.json");
    }

    public AppSessionState Load()
    {
        if (!File.Exists(StateFilePath))
            return new AppSessionState();

        try
        {
            var json = File.ReadAllText(StateFilePath);
            return JsonSerializer.Deserialize<AppSessionState>(json, JsonOptions) ?? new AppSessionState();
        }
        catch
        {
            return new AppSessionState();
        }
    }

    public void Save(AppSessionState state)
    {
        var dir = Path.GetDirectoryName(StateFilePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(state, JsonOptions);
        File.WriteAllText(StateFilePath, json);
    }
}
