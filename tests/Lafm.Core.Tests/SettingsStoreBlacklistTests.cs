using Lafm.Core.Parsing;
using Lafm.Core.Settings;

namespace Lafm.Core.Tests;

public sealed class SettingsStoreBlacklistTests : IDisposable
{
    private readonly string _settingsPath;

    public SettingsStoreBlacklistTests()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lafm-settings-blacklist-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        _settingsPath = Path.Combine(dir, "settings.json");
    }

    public void Dispose()
    {
        try
        {
            var dir = Path.GetDirectoryName(_settingsPath);
            if (dir is not null)
                Directory.Delete(dir, recursive: true);
        }
        catch { /* ignore */ }
    }

    [Fact]
    public void Save_and_load_round_trips_token_blacklist()
    {
        var store = new SettingsStore(_settingsPath);
        var settings = new AppSettings
        {
            TokenBlacklist = ["BrRip", "x264", "YIFY"]
        };

        store.Save(settings);
        var loaded = store.Load();

        Assert.Equal(3, loaded.TokenBlacklist.Count);
        Assert.Contains("BrRip", loaded.TokenBlacklist, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("YIFY", loaded.TokenBlacklist, StringComparer.OrdinalIgnoreCase);
    }
}
