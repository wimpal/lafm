using System.Collections.Concurrent;

namespace Lafm.Core.Subtitles;

public sealed class SubtitleContentCache
{
    private readonly ConcurrentDictionary<int, byte[]> _contentByFileId = new();

    public bool TryGet(int fileId, out byte[] content) => _contentByFileId.TryGetValue(fileId, out content!);

    public void Set(int fileId, byte[] content) => _contentByFileId[fileId] = content;
}
