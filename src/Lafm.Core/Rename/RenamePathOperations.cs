namespace Lafm.Core.Rename;

public static class RenamePathOperations
{
    public static bool NeedsRename(string oldPath, string newPath) =>
        !string.Equals(Path.GetFullPath(oldPath), Path.GetFullPath(newPath), StringComparison.Ordinal);

    public static bool PathsEqualIgnoreCase(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    public static void Move(string source, string destination)
    {
        var sourceFull = Path.GetFullPath(source);
        var destinationFull = Path.GetFullPath(destination);

        if (string.Equals(sourceFull, destinationFull, StringComparison.Ordinal))
            return;

        if (string.Equals(sourceFull, destinationFull, StringComparison.OrdinalIgnoreCase))
        {
            var temp = sourceFull + ".lafm-" + Guid.NewGuid().ToString("N");
            if (File.Exists(source))
            {
                File.Move(source, temp);
                File.Move(temp, destination);
            }
            else
            {
                Directory.Move(source, temp);
                Directory.Move(temp, destination);
            }

            return;
        }

        if (File.Exists(source))
        {
            var parent = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(parent))
                Directory.CreateDirectory(parent);
            File.Move(source, destination);
        }
        else if (Directory.Exists(source))
            Directory.Move(source, destination);
    }
}
