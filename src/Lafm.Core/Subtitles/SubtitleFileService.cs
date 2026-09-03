using System.Security.Cryptography;
using System.Text;

namespace Lafm.Core.Subtitles;

public sealed class SubtitleFileSnapshot
{
    public required string FullPath { get; init; }
    public required long Length { get; init; }
    public required DateTime LastWriteTimeUtc { get; init; }
    public required byte[] ContentHash { get; init; }
}

public sealed class SubtitleFileLoadResult
{
    public required List<SubtitleCue> Cues { get; init; }
    public required SubtitleFileSnapshot Snapshot { get; init; }
}

public static class SubtitleFileService
{
    public static SubtitleFileLoadResult Load(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Subtitle file not found.", path);

        var bytes = File.ReadAllBytes(path);
        var info = new FileInfo(path);
        var snapshot = new SubtitleFileSnapshot
        {
            FullPath = Path.GetFullPath(path),
            Length = info.Length,
            LastWriteTimeUtc = info.LastWriteTimeUtc,
            ContentHash = SHA256.HashData(bytes),
        };

        var text = SubtitleTextEncoding.Decode(bytes);
        var cues = SrtDocumentParser.Parse(text);

        return new SubtitleFileLoadResult { Cues = cues, Snapshot = snapshot };
    }

    public static void Save(string path, IReadOnlyList<SubtitleCue> cues, SubtitleFileSnapshot originalSnapshot)
    {
        var fullPath = Path.GetFullPath(path);

        if (!File.Exists(fullPath))
            throw new InvalidOperationException("File was deleted since it was loaded.");

        var info = new FileInfo(fullPath);
        if (info.Length != originalSnapshot.Length
            || info.LastWriteTimeUtc != originalSnapshot.LastWriteTimeUtc)
        {
            var currentBytes = File.ReadAllBytes(fullPath);
            var currentHash = SHA256.HashData(currentBytes);
            if (!currentHash.AsSpan().SequenceEqual(originalSnapshot.ContentHash))
                throw new InvalidOperationException("File was modified externally since it was loaded.");
        }

        var content = SrtDocumentWriter.Write(cues);
        var dir = Path.GetDirectoryName(fullPath)!;
        var tempPath = Path.Combine(dir, $".{Path.GetFileName(fullPath)}.tmp");

        File.WriteAllText(tempPath, content, Encoding.UTF8);
        File.Move(tempPath, fullPath, overwrite: true);
    }
}
