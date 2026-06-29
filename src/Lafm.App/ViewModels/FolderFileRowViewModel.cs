using Lafm.Core.Media;

namespace Lafm.App.ViewModels;

public sealed class FolderFileRowViewModel
{
    public string FileName { get; }
    public string Extension { get; }
    public string SizeDisplay { get; }

    public FolderFileRowViewModel(FolderFileEntry entry)
    {
        FileName = entry.FileName;
        Extension = entry.Extension;
        SizeDisplay = FormatSize(entry.SizeBytes);
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024)
            return $"{bytes} B";

        var kb = bytes / 1024d;
        if (kb < 1024)
            return $"{kb:0.#} KB";

        var mb = kb / 1024d;
        if (mb < 1024)
            return $"{mb:0.#} MB";

        var gb = mb / 1024d;
        return $"{gb:0.##} GB";
    }
}
