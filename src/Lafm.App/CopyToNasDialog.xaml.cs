using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Lafm.App.ViewModels;
using Lafm.Core.Transfer;

namespace Lafm.App;

public partial class CopyToNasDialog : Window
{
    private readonly List<CopySelectionItem> _items;
    private readonly ICollectionView _view;

    public IReadOnlyList<string> SelectedFolders { get; private set; } = [];

    public CopyToNasDialog(IReadOnlyList<CopySelectionItem> items, string prompt)
    {
        _items = items.ToList();
        InitializeComponent();
        PromptText.Text = prompt;
        ItemsList.ItemsSource = _items;
        _view = CollectionViewSource.GetDefaultView(ItemsList.ItemsSource);
        _view.Filter = FilterItem;
        FilterBox.SelectionChanged += FilterChanged;
        SearchBox.TextChanged += SearchChanged;
    }

    private void SearchChanged(object sender, TextChangedEventArgs e) => _view.Refresh();

    private void FilterChanged(object sender, SelectionChangedEventArgs e) => _view.Refresh();

    private bool FilterItem(object obj)
    {
        if (obj is not CopySelectionItem item)
            return false;

        var search = SearchBox.Text.Trim();
        if (search.Length > 0
            && !item.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase))
            return false;

        var filter = (FilterBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All";
        return filter switch
        {
            "Missing on NAS" => item.NasStatus == NasComparisonStatus.Missing,
            "Different on NAS" => item.NasStatus is NasComparisonStatus.Different or NasComparisonStatus.ExtraFiles,
            "Already complete" => item.NasStatus == NasComparisonStatus.Complete,
            "Selected only" => item.IsSelected,
            _ => true
        };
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
