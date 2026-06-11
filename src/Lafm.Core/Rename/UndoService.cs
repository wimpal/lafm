namespace Lafm.Core.Rename;

public sealed class UndoService
{
    private RenameBatch? _lastBatch;

    public bool CanUndo => _lastBatch is { Pairs.Count: > 0 };

    public void Record(RenameBatch batch) => _lastBatch = batch;

    public void Clear() => _lastBatch = null;

    public RenameResult Undo()
    {
        if (_lastBatch is null || _lastBatch.Pairs.Count == 0)
            return new RenameResult { Success = false, ErrorMessage = "Nothing to undo." };

        try
        {
            foreach (var pair in _lastBatch.Pairs.AsEnumerable().Reverse())
            {
                if (!PathsEqual(pair.OldFullPath, pair.NewFullPath))
                {
                    if (File.Exists(pair.NewFullPath))
                        File.Move(pair.NewFullPath, pair.OldFullPath);
                    else if (Directory.Exists(pair.NewFullPath))
                        Directory.Move(pair.NewFullPath, pair.OldFullPath);
                }
            }

            _lastBatch = null;
            return new RenameResult { Success = true };
        }
        catch (Exception ex)
        {
            return new RenameResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    private static bool PathsEqual(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
}
