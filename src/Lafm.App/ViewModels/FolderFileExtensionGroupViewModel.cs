namespace Lafm.App.ViewModels;

public sealed class FolderFileExtensionGroupViewModel
{
    public string Extension { get; }
    public int Count { get; }
    public string DeleteButtonText { get; }

    public FolderFileExtensionGroupViewModel(string extension, int count)
    {
        Extension = extension;
        Count = count;
        DeleteButtonText = $"Delete all {extension} ({count})";
    }
}
