namespace Lafm.Core.Rename;

public sealed class UndoService
{
    private readonly Stack<RenameBatch> _batches = new();

    public bool CanUndo => _batches.Count > 0;

    public IReadOnlyList<RenameBatch> History => _batches.ToList();

    public void Record(RenameBatch batch)
    {
        if (batch.Pairs.Count > 0)
            _batches.Push(batch);
    }

    public void LoadHistory(IEnumerable<RenameBatch> batches)
    {
        _batches.Clear();
        foreach (var batch in batches.Reverse().Where(b => b.Pairs.Count > 0))
            _batches.Push(batch);
    }

    public void Clear() => _batches.Clear();

    public RenameResult Undo()
    {
        if (_batches.Count == 0)
            return new RenameResult { Success = false, ErrorMessage = "Nothing to undo." };

        try
        {
            var batch = _batches.Peek();
            foreach (var pair in batch.Pairs.AsEnumerable().Reverse())
            {
                if (RenamePathOperations.NeedsRename(pair.OldFullPath, pair.NewFullPath))
                    RenamePathOperations.Move(pair.NewFullPath, pair.OldFullPath);
            }

            _batches.Pop();
            return new RenameResult { Success = true };
        }
        catch (Exception ex)
        {
            return new RenameResult { Success = false, ErrorMessage = ex.Message };
        }
    }
}
