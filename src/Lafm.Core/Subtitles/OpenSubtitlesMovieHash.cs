namespace Lafm.Core.Subtitles;

public static class OpenSubtitlesMovieHash
{
    private const int ChunkSize = 65536;

    public static (string Hash, long ByteSize) Compute(string filePath)
    {
        var fileInfo = new FileInfo(filePath);
        if (!fileInfo.Exists)
            throw new FileNotFoundException("Video file not found.", filePath);

        var size = fileInfo.Length;
        if (size < ChunkSize * 2)
            throw new InvalidOperationException("Video file is too small for OpenSubtitles hash calculation.");

        using var stream = File.OpenRead(filePath);
        var buffer = new byte[ChunkSize];
        long hash = size;

        _ = ReadChunk(stream, buffer);
        hash += SumLittleEndianUInt64(buffer);

        stream.Seek(-ChunkSize, SeekOrigin.End);
        _ = ReadChunk(stream, buffer);
        hash += SumLittleEndianUInt64(buffer);

        return (hash.ToString("x16"), size);
    }

    private static int ReadChunk(Stream stream, byte[] buffer)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = stream.Read(buffer, total, buffer.Length - total);
            if (read == 0)
                break;
            total += read;
        }

        return total;
    }

    private static long SumLittleEndianUInt64(byte[] buffer)
    {
        long sum = 0;
        for (var i = 0; i + 7 < buffer.Length; i += 8)
            sum += unchecked((long)BitConverter.ToUInt64(buffer, i));

        return sum;
    }
}
