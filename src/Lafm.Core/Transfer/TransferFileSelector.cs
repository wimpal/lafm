using Lafm.Core.Media;
using Lafm.Core.Settings;

namespace Lafm.Core.Transfer;

public static class TransferFileSelector
{
    /// <summary>
    /// Files included in copy and NAS comparison. Video libraries use video + sidecar
    /// extensions; Books copies every file under the folder (comics, ebooks, etc.).
    /// </summary>
    public static List<string> GetTransferFiles(string folder, AppSettings settings)
    {
        if (!Directory.Exists(folder))
            return [];

        var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
        if (MediaItemDetector.IsUnderBooksRoot(folder, settings))
            return files.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();

        return files
            .Where(f => MediaItemDetector.IsVideoFile(f, settings)
                || MediaItemDetector.IsSidecarFile(f, settings))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
