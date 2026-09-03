using Lafm.Core.Media;
using Lafm.Core.Settings;
using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class SubtitleSidecarLocatorTests : IDisposable
{
    private readonly string _root;
    private readonly AppSettings _settings;

    public SubtitleSidecarLocatorTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-sidecar-locator-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _settings = new AppSettings
        {
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".srt", ".nfo"]
        };
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void HasExternalSubtitles_true_when_sidecar_in_subfolder()
    {
        var folder = Path.Combine(_root, "Movie (2020)");
        var subs = Path.Combine(folder, "subs");
        Directory.CreateDirectory(subs);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        File.WriteAllText(video, "x");
        File.WriteAllText(Path.Combine(subs, "Movie (2020).en.srt"), "subs");

        Assert.True(MediaItemDetector.HasExternalSubtitles(video, _settings));
        Assert.True(SubtitleSidecarLocator.HasMisplacedSubtitles(video, _settings));
        Assert.False(SubtitleSidecarLocator.HasColocatedSubtitles(video, _settings));
    }

    [Fact]
    public void FindSubfolderSidecars_matches_mismatched_release_name_for_single_video()
    {
        var folder = Path.Combine(_root, "The Breakfast Club (1985)");
        var subs = Path.Combine(folder, "Subs");
        Directory.CreateDirectory(subs);
        var video = Path.Combine(folder, "The Breakfast Club (1985).mkv");
        File.WriteAllText(video, "x");
        File.WriteAllText(Path.Combine(subs, "the.breakfast.club.1985.eng.srt"), "subs");

        var matches = SubtitleSidecarLocator.FindSubfolderSidecars(video, _settings);

        Assert.Single(matches);
    }

    [Fact]
    public void BuildRelocateTargetPath_renames_mismatched_file_to_video_stem()
    {
        var folder = Path.Combine(_root, "The Breakfast Club (1985)");
        Directory.CreateDirectory(folder);
        var video = Path.Combine(folder, "The Breakfast Club (1985).mkv");
        var source = Path.Combine(folder, "Subs", "the.breakfast.club.1985.eng.srt");

        var target = SubtitleSidecarLocator.BuildRelocateTargetPath(video, source);

        Assert.Equal(Path.Combine(folder, "The Breakfast Club (1985).eng.srt"), target);
    }

    [Theory]
    [InlineData("EN")]
    [InlineData("en")]
    [InlineData("ENG")]
    [InlineData("eng")]
    public void BuildRelocateTargetPath_preserves_language_code_suffix_from_filename(string languageCode)
    {
        var folder = Path.Combine(_root, "Movie (2020)");
        Directory.CreateDirectory(folder);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        var source = Path.Combine(folder, "subs", $"subtitle.{languageCode}.srt");

        var target = SubtitleSidecarLocator.BuildRelocateTargetPath(video, source);

        Assert.Equal(Path.Combine(folder, $"Movie (2020).{languageCode}.srt"), target);
    }

    [Fact]
    public void BuildPlanForFolder_handles_nested_movie_folders()
    {
        var settings = new AppSettings
        {
            PcMoviesPath = _root,
            VideoExtensions = [".mkv"],
            SidecarExtensions = [".srt", ".nfo"]
        };
        var collection = Path.Combine(_root, "Collection");
        var movie = Path.Combine(collection, "Movie (2020)");
        var subs = Path.Combine(movie, "subs");
        Directory.CreateDirectory(subs);
        var video = Path.Combine(movie, "Movie (2020).mkv");
        var source = Path.Combine(subs, "wrong-name.srt");
        File.WriteAllText(video, "x");
        File.WriteAllText(source, "subs");

        var service = new SubtitleRelocateService();
        var plan = service.BuildPlanForFolder(collection, settings);

        Assert.Single(plan.Items);
        Assert.Equal(Path.Combine(movie, "Movie (2020).srt"), plan.Items[0].NewFullPath);
    }

    [Fact]
    public void FindSubfolderSidecars_matches_generic_name_for_single_video()
    {
        var folder = Path.Combine(_root, "Movie (2020)");
        var subs = Path.Combine(folder, "Subtitles");
        Directory.CreateDirectory(subs);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        File.WriteAllText(video, "x");
        File.WriteAllText(Path.Combine(subs, "english.srt"), "subs");

        var matches = SubtitleSidecarLocator.FindSubfolderSidecars(video, _settings);

        Assert.Single(matches);
    }

    [Fact]
    public void BuildRelocateTargetPath_preserves_language_suffix()
    {
        var folder = Path.Combine(_root, "Movie (2020)");
        Directory.CreateDirectory(folder);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        var source = Path.Combine(folder, "subs", "Movie (2020).en.srt");

        var target = SubtitleSidecarLocator.BuildRelocateTargetPath(video, source);

        Assert.Equal(Path.Combine(folder, "Movie (2020).en.srt"), target);
    }

    [Fact]
    public void BuildRelocateTargetPath_maps_generic_english_name()
    {
        var folder = Path.Combine(_root, "Movie (2020)");
        Directory.CreateDirectory(folder);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        var source = Path.Combine(folder, "subs", "english.srt");

        var target = SubtitleSidecarLocator.BuildRelocateTargetPath(video, source);

        Assert.Equal(Path.Combine(folder, "Movie (2020).en.srt"), target);
    }

    [Fact]
    public void SubtitleRelocateService_moves_sidecar_next_to_video()
    {
        var folder = Path.Combine(_root, "Movie (2020)");
        var subs = Path.Combine(folder, "subs");
        Directory.CreateDirectory(subs);
        var video = Path.Combine(folder, "Movie (2020).mkv");
        var source = Path.Combine(subs, "Movie (2020).srt");
        File.WriteAllText(video, "x");
        File.WriteAllText(source, "subs");

        var service = new SubtitleRelocateService();
        var plan = service.BuildPlan(video, _settings);
        service.Execute(plan);

        Assert.False(File.Exists(source));
        Assert.True(File.Exists(Path.Combine(folder, "Movie (2020).srt")));
        Assert.False(Directory.Exists(subs));
    }

    [Fact]
    public void FindRelocateCandidatesForFolder_matches_generic_subs_in_per_episode_folders()
    {
        var season = Path.Combine(_root, "Show Season 01");
        Directory.CreateDirectory(season);
        var video1 = Path.Combine(season, "Show.S01E01.mkv");
        var video2 = Path.Combine(season, "Show.S01E02.mkv");
        File.WriteAllText(video1, "x");
        File.WriteAllText(video2, "x");

        var subs1 = Path.Combine(season, "subs", "Show.S01E01");
        var subs2 = Path.Combine(season, "subs", "Show.S01E02");
        Directory.CreateDirectory(subs1);
        Directory.CreateDirectory(subs2);
        var source1 = Path.Combine(subs1, "english.srt");
        var source2 = Path.Combine(subs2, "english.srt");
        File.WriteAllText(source1, "subs");
        File.WriteAllText(source2, "subs");

        var candidates = SubtitleSidecarLocator.FindRelocateCandidatesForFolder(season, _settings);

        Assert.Equal(2, candidates.Count);
        Assert.Contains(candidates, c =>
            Rename.RenamePathOperations.PathsEqualIgnoreCase(c.VideoPath, video1)
            && Rename.RenamePathOperations.PathsEqualIgnoreCase(c.SourcePath, source1)
            && string.Equals(c.TargetPath, Path.Combine(season, "Show.S01E01.en.srt"), StringComparison.OrdinalIgnoreCase));
        Assert.Contains(candidates, c =>
            Rename.RenamePathOperations.PathsEqualIgnoreCase(c.VideoPath, video2)
            && Rename.RenamePathOperations.PathsEqualIgnoreCase(c.SourcePath, source2)
            && string.Equals(c.TargetPath, Path.Combine(season, "Show.S01E02.en.srt"), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void BuildPlanForFolder_handles_per_episode_subfolders_with_generic_names()
    {
        var season = Path.Combine(_root, "Show Season 01");
        Directory.CreateDirectory(season);
        var video1 = Path.Combine(season, "Show.S01E01.mkv");
        var video2 = Path.Combine(season, "Show.S01E02.mkv");
        File.WriteAllText(video1, "x");
        File.WriteAllText(video2, "x");

        var subs1 = Path.Combine(season, "subs", "Show.S01E01");
        var subs2 = Path.Combine(season, "subs", "Show.S01E02");
        Directory.CreateDirectory(subs1);
        Directory.CreateDirectory(subs2);
        File.WriteAllText(Path.Combine(subs1, "english.srt"), "subs");
        File.WriteAllText(Path.Combine(subs2, "english.srt"), "subs");

        var service = new SubtitleRelocateService();
        var plan = service.BuildPlanForFolder(season, _settings);

        Assert.Equal(2, plan.Items.Count);
        Assert.All(plan.Items, item =>
            Assert.EndsWith(".en.srt", item.NewFullPath, StringComparison.OrdinalIgnoreCase));

        service.Execute(plan);

        Assert.True(File.Exists(Path.Combine(season, "Show.S01E01.en.srt")));
        Assert.True(File.Exists(Path.Combine(season, "Show.S01E02.en.srt")));
        Assert.False(Directory.Exists(Path.Combine(season, "subs")));
    }

    [Fact]
    public void FindRelocateCandidatesForFolder_leaves_flat_generic_subs_unmatched_for_multi_episode_season()
    {
        var season = Path.Combine(_root, "Show Season 01");
        var subs = Path.Combine(season, "subs");
        Directory.CreateDirectory(subs);
        File.WriteAllText(Path.Combine(season, "Show.S01E01.mkv"), "x");
        File.WriteAllText(Path.Combine(season, "Show.S01E02.mkv"), "x");
        File.WriteAllText(Path.Combine(subs, "english.srt"), "subs");
        File.WriteAllText(Path.Combine(subs, "german.srt"), "subs");

        var candidates = SubtitleSidecarLocator.FindRelocateCandidatesForFolder(season, _settings);
        var unassigned = SubtitleSidecarLocator.CountUnassignedMisplacedSubtitles(season, _settings);

        Assert.Empty(candidates);
        Assert.Equal(2, unassigned);
    }
}
