using Lafm.Core.Settings;
using Lafm.Core.State;
using Lafm.Core.Transfer;

namespace Lafm.Core.Tests;

public sealed class SessionPathUpdaterNasRootTests
{
    [Fact]
    public void RemapNasRoots_rewrites_override_values_and_last_nas_selection()
    {
        var previous = new AppSettings
        {
            NasMoviesPath = @"\\192.168.0.170\Media\Movies",
            NasDocumentariesPath = @"\\192.168.0.170\Media\Documentaries",
            NasShowsPath = @"\\192.168.0.170\Media\Shows",
            NasBooksPath = @"\\192.168.0.170\Media\Books"
        };
        var next = new AppSettings
        {
            NasMoviesPath = @"\\192.168.1.142\Media\Movies",
            NasDocumentariesPath = @"\\192.168.1.142\Media\Documentaries",
            NasShowsPath = @"\\192.168.1.142\Media\Shows",
            NasBooksPath = @"\\192.168.1.142\Media\Books",
            SubtitleMissingIgnorePaths =
            [
                @"D:\Legally acquired files\movies\Local Only",
                @"\\192.168.0.170\Media\Movies\James Bond\Dr No.mp4"
            ]
        };

        var pcSource = @"D:\Legally acquired files\Documentaries\Untold Raygun Breaking Badly (2026)";
        var session = new AppSessionState
        {
            LastNasSelectedPath = @"\\192.168.0.170\Media\Movies\Marvel\Thor (2011)",
            LastPcSelectedPath = @"D:\Legally acquired files\Documentaries",
            NasParentOverridesBySource = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [pcSource] = @"\\192.168.0.170\Media\Documentaries",
                [@"D:\Legally acquired files\movies\Star Wars"] = @"\\192.168.0.170\Media\Movies\Star Wars"
            }
        };
        var liveOverrides = new Dictionary<string, string>(session.NasParentOverridesBySource, StringComparer.OrdinalIgnoreCase);

        SessionPathUpdater.RemapNasRoots(previous, next, session, liveOverrides);

        Assert.Equal(@"\\192.168.1.142\Media\Movies\Marvel\Thor (2011)", session.LastNasSelectedPath);
        Assert.Equal(@"D:\Legally acquired files\Documentaries", session.LastPcSelectedPath);
        Assert.Equal(@"\\192.168.1.142\Media\Documentaries", session.NasParentOverridesBySource[pcSource]);
        Assert.Equal(@"\\192.168.1.142\Media\Movies\Star Wars",
            session.NasParentOverridesBySource[@"D:\Legally acquired files\movies\Star Wars"]);
        Assert.Equal(@"\\192.168.1.142\Media\Documentaries", liveOverrides[pcSource]);
        Assert.Contains(@"D:\Legally acquired files\movies\Local Only", next.SubtitleMissingIgnorePaths);
        Assert.Contains(@"\\192.168.1.142\Media\Movies\James Bond\Dr No.mp4", next.SubtitleMissingIgnorePaths);
        Assert.DoesNotContain(next.SubtitleMissingIgnorePaths, p => p.Contains("192.168.0.170", StringComparison.Ordinal));
    }

    [Fact]
    public void RemapNasRoots_skips_empty_new_root_without_touching_other_libraries()
    {
        var previous = new AppSettings
        {
            NasMoviesPath = @"\\192.168.0.170\Media\Movies",
            NasDocumentariesPath = @"\\192.168.0.170\Media\Documentaries"
        };
        var next = new AppSettings
        {
            NasMoviesPath = @"\\192.168.1.142\Media\Movies",
            NasDocumentariesPath = ""
        };
        var session = new AppSessionState
        {
            NasParentOverridesBySource = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [@"D:\pc\docs\Film"] = @"\\192.168.0.170\Media\Documentaries",
                [@"D:\pc\movies\Film"] = @"\\192.168.0.170\Media\Movies\Collection"
            }
        };

        SessionPathUpdater.RemapNasRoots(previous, next, session);

        Assert.Equal(@"\\192.168.0.170\Media\Documentaries", session.NasParentOverridesBySource[@"D:\pc\docs\Film"]);
        Assert.Equal(@"\\192.168.1.142\Media\Movies\Collection", session.NasParentOverridesBySource[@"D:\pc\movies\Film"]);
    }

    [Fact]
    public void After_nas_ip_change_copy_destination_uses_new_root_even_with_override()
    {
        var settings = new AppSettings
        {
            PcDocumentariesPath = @"D:\Legally acquired files\Documentaries",
            NasDocumentariesPath = @"\\192.168.1.142\Media\Documentaries"
        };
        var source = Path.Combine(settings.PcDocumentariesPath, "Untold Raygun Breaking Badly (2026)");
        var overrideParent = @"\\192.168.1.142\Media\Documentaries";

        var dest = NasPathMapper.ResolveNasDestinationFolder(source, settings, overrideParent);

        Assert.Equal(
            Path.Combine(@"\\192.168.1.142\Media\Documentaries", "Untold Raygun Breaking Badly (2026)"),
            dest);
        Assert.DoesNotContain("192.168.0.170", dest, StringComparison.Ordinal);
    }

    [Fact]
    public void Changing_nas_documentaries_path_changes_default_destination()
    {
        var settings = new AppSettings
        {
            PcDocumentariesPath = @"D:\Legally acquired files\Documentaries",
            NasDocumentariesPath = @"\\192.168.0.170\Media\Documentaries"
        };
        var source = Path.Combine(settings.PcDocumentariesPath, "Untold Raygun Breaking Badly (2026)");

        var oldDest = NasPathMapper.GetDefaultNasDestinationFolder(source, settings);
        settings.NasDocumentariesPath = @"\\192.168.1.142\Media\Documentaries";
        var newDest = NasPathMapper.GetDefaultNasDestinationFolder(source, settings);

        Assert.Equal(
            Path.Combine(@"\\192.168.0.170\Media\Documentaries", "Untold Raygun Breaking Badly (2026)"),
            oldDest);
        Assert.Equal(
            Path.Combine(@"\\192.168.1.142\Media\Documentaries", "Untold Raygun Breaking Badly (2026)"),
            newDest);
    }
}
