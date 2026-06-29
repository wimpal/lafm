using Lafm.Core.Media;

namespace Lafm.Core.Tests;

public sealed class FolderSelectionNormalizerTests
{
    [Fact]
    public void Keeps_sibling_paths_unchanged()
    {
        var paths = new[]
        {
            @"D:\Movies\Film A",
            @"D:\Movies\Film B",
            @"D:\Movies\Film C"
        };

        var result = FolderSelectionNormalizer.NormalizeTopLevelSelections(paths);

        Assert.Equal(3, result.Count);
        Assert.Contains(@"D:\Movies\Film A", result);
        Assert.Contains(@"D:\Movies\Film B", result);
        Assert.Contains(@"D:\Movies\Film C", result);
    }

    [Fact]
    public void Removes_child_when_parent_also_selected()
    {
        var paths = new[]
        {
            @"D:\Movies\Collection",
            @"D:\Movies\Collection\Film A",
            @"D:\Movies\Collection\Film B"
        };

        var result = FolderSelectionNormalizer.NormalizeTopLevelSelections(paths);

        Assert.Single(result);
        Assert.Equal(@"D:\Movies\Collection", result[0]);
    }

    [Fact]
    public void Keeps_unrelated_nested_branches()
    {
        var paths = new[]
        {
            @"D:\Movies\Show A\Season 1",
            @"D:\Movies\Show B\Season 1"
        };

        var result = FolderSelectionNormalizer.NormalizeTopLevelSelections(paths);

        Assert.Equal(2, result.Count);
        Assert.Contains(@"D:\Movies\Show A\Season 1", result);
        Assert.Contains(@"D:\Movies\Show B\Season 1", result);
    }

    [Fact]
    public void Removes_deep_descendant_when_ancestor_selected()
    {
        var paths = new[]
        {
            @"D:\Movies\Show",
            @"D:\Movies\Show\Season 1",
            @"D:\Movies\Show\Season 1\Episode 1"
        };

        var result = FolderSelectionNormalizer.NormalizeTopLevelSelections(paths);

        Assert.Single(result);
        Assert.Equal(@"D:\Movies\Show", result[0]);
    }

    [Fact]
    public void Deduplicates_case_insensitive_paths()
    {
        var paths = new[]
        {
            @"D:\Movies\Film",
            @"d:\movies\film"
        };

        var result = FolderSelectionNormalizer.NormalizeTopLevelSelections(paths);

        Assert.Single(result);
    }
}
