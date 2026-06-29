using Lafm.Core.Media;

namespace Lafm.Core.Tests;

public class FolderTreeNavigatorTests : IDisposable
{
    private readonly string _root;

    public FolderTreeNavigatorTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-nav-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void GetAdjacentMediaFolder_advances_to_next_visible_sibling_even_without_video_files()
    {
        var movieA = Path.Combine(_root, "Killers of the Flower Moon (2023)");
        var collection = Path.Combine(_root, "Kingsman");
        var movieB = Path.Combine(_root, "Klaus (2019)");
        Directory.CreateDirectory(movieA);
        Directory.CreateDirectory(collection);
        Directory.CreateDirectory(movieB);
        File.WriteAllText(Path.Combine(movieA, "Killers of the Flower Moon (2023).mkv"), "x");
        File.WriteAllText(Path.Combine(movieB, "Klaus (2019).mkv"), "x");

        var next = FolderTreeNavigator.GetAdjacentMediaFolder(movieA, 1);

        Assert.Equal(Path.GetFullPath(collection), next);
    }

    [Fact]
    public void GetAdjacentMediaFolder_steps_backward_to_previous_sibling()
    {
        var movieA = Path.Combine(_root, "Killers of the Flower Moon (2023)");
        var collection = Path.Combine(_root, "Kingsman");
        Directory.CreateDirectory(movieA);
        Directory.CreateDirectory(collection);

        var previous = FolderTreeNavigator.GetAdjacentMediaFolder(collection, -1);

        Assert.Equal(Path.GetFullPath(movieA), previous);
    }
}
