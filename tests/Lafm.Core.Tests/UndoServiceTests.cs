using Lafm.Core.Rename;

namespace Lafm.Core.Tests;

public sealed class UndoServiceTests : IDisposable
{
    private readonly string _root;

    public UndoServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "lafm-undo-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* ignore */ }
    }

    [Fact]
    public void Undo_reverses_last_batch_in_lifo_order()
    {
        var fileA = Path.Combine(_root, "a.txt");
        var fileB = Path.Combine(_root, "b.txt");
        File.WriteAllText(fileA, "a");

        var service = new UndoService();
        service.Record(new RenameBatch
        {
            Pairs = [new RenamePair(fileA, fileB)]
        });
        File.Move(fileA, fileB);

        var result = service.Undo();

        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(File.Exists(fileA));
        Assert.False(File.Exists(fileB));
        Assert.False(service.CanUndo);
    }

    [Fact]
    public void Undo_supports_multiple_batches()
    {
        var first = Path.Combine(_root, "first.txt");
        var second = Path.Combine(_root, "second.txt");
        var third = Path.Combine(_root, "third.txt");
        File.WriteAllText(first, "1");

        var service = new UndoService();
        service.Record(new RenameBatch { Pairs = [new RenamePair(first, second)] });
        File.Move(first, second);
        service.Record(new RenameBatch { Pairs = [new RenamePair(second, third)] });
        File.Move(second, third);

        Assert.True(service.Undo().Success);
        Assert.True(File.Exists(second));
        Assert.True(service.CanUndo);

        Assert.True(service.Undo().Success);
        Assert.True(File.Exists(first));
        Assert.False(service.CanUndo);
    }

    [Fact]
    public void LoadHistory_restores_stack_for_session_persistence()
    {
        var batch1 = new RenameBatch { Pairs = [new RenamePair("a", "b")] };
        var batch2 = new RenameBatch { Pairs = [new RenamePair("c", "d")] };

        var service = new UndoService();
        service.LoadHistory([batch1, batch2]);

        Assert.True(service.CanUndo);
        Assert.Equal(2, service.History.Count);
    }

    [Fact]
    public void Undo_returns_error_when_empty()
    {
        var service = new UndoService();
        var result = service.Undo();
        Assert.False(result.Success);
        Assert.Contains("Nothing to undo", result.ErrorMessage);
    }
}
