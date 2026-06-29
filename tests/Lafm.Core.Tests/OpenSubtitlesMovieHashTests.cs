using Lafm.Core.Subtitles;

namespace Lafm.Core.Tests;

public class OpenSubtitlesMovieHashTests : IDisposable
{
    private readonly string _path;

    public OpenSubtitlesMovieHashTests()
    {
        _path = Path.Combine(Path.GetTempPath(), "lafm-os-hash-" + Guid.NewGuid().ToString("N"));
        CreateHashableFile(_path, 200_000);
    }

    public void Dispose()
    {
        try { File.Delete(_path); } catch { }
    }

    [Fact]
    public void Compute_returns_stable_hash_for_same_file()
    {
        var first = OpenSubtitlesMovieHash.Compute(_path);
        var second = OpenSubtitlesMovieHash.Compute(_path);

        Assert.Equal(first.Hash, second.Hash);
        Assert.Equal(new FileInfo(_path).Length, first.ByteSize);
    }

    [Fact]
    public void Compute_changes_when_file_size_changes()
    {
        var original = OpenSubtitlesMovieHash.Compute(_path);
        CreateHashableFile(_path, 200_001);
        var changed = OpenSubtitlesMovieHash.Compute(_path);

        Assert.NotEqual(original.Hash, changed.Hash);
    }

    private static void CreateHashableFile(string path, int size)
    {
        using var stream = File.Create(path);
        var buffer = new byte[8192];
        var remaining = size;
        while (remaining > 0)
        {
            var write = Math.Min(buffer.Length, remaining);
            stream.Write(buffer, 0, write);
            remaining -= write;
        }
    }
}
