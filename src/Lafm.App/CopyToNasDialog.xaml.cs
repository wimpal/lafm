using System.Windows;
using Lafm.App.ViewModels;

namespace Lafm.App;

public partial class CopyToNasDialog : Window
{
    private readonly List<CopySelectionItem> _items;

    public IReadOnlyList<string> SelectedFolders { get; private set; } = [];

    public CopyToNasDialog(IReadOnlyList<CopySelectionItem> items, string prompt)
    {
        InitializeComponent();
        _items = items.ToList();
        PromptText.Text = prompt;
        ItemsList.ItemsSource = _items;
    }

    private void SelectAllClick(object sender, RoutedEventArgs e)
    {
        foreach (var item in _items)
            item.IsSelected = true;
    }

    private void SelectNoneClick(object sender, RoutedEventArgs e)
    {
        foreach (var item in _items)
            item.IsSelected = false;
    }

    private void OkClick(object sender, RoutedEventArgs e)
    {
        SelectedFolders = _items
            .Where(i => i.IsSelected)
            .Select(i => i.FullPath)
            .ToList();

        if (SelectedFolders.Count == 0)
        {
            MessageBox.Show(
                "Select at least one folder to copy.",
                "Copy to NAS",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        DialogResult = true;
    }
}
