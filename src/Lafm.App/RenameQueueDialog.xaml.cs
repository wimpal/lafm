using System.Collections.ObjectModel;
using System.Windows;
using Lafm.Core.State;

namespace Lafm.App;

public partial class RenameQueueDialog : Window
{
    public ObservableCollection<RenameQueueItem> Items { get; }

    public RenameQueueDialog(IEnumerable<RenameQueueItem> items)
    {
        InitializeComponent();
        Items = new ObservableCollection<RenameQueueItem>(items);
        QueueGrid.ItemsSource = Items;
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        SummaryText.Text = $"{Items.Count} item(s) · " +
                           $"{Items.Count(i => i.Status == QueueItemStatus.Pending)} pending · " +
                           $"{Items.Count(i => i.Status == QueueItemStatus.Completed)} completed · " +
                           $"{Items.Count(i => i.Status == QueueItemStatus.Failed)} failed";
    }

    private void RemoveClick(object sender, RoutedEventArgs e)
    {
        if (QueueGrid.SelectedItem is RenameQueueItem item)
        {
            Items.Remove(item);
            UpdateSummary();
        }
    }

    private void MoveUpClick(object sender, RoutedEventArgs e)
    {
        var index = QueueGrid.SelectedIndex;
        if (index <= 0)
            return;

        Items.Move(index, index - 1);
        QueueGrid.SelectedIndex = index - 1;
    }

    private void MoveDownClick(object sender, RoutedEventArgs e)
    {
        var index = QueueGrid.SelectedIndex;
        if (index < 0 || index >= Items.Count - 1)
            return;

        Items.Move(index, index + 1);
        QueueGrid.SelectedIndex = index + 1;
    }

    private void ClearCompletedClick(object sender, RoutedEventArgs e)
    {
        for (var i = Items.Count - 1; i >= 0; i--)
        {
            if (Items[i].Status == QueueItemStatus.Completed)
                Items.RemoveAt(i);
        }

        UpdateSummary();
    }

    private void RetryFailedClick(object sender, RoutedEventArgs e)
    {
        foreach (var item in Items.Where(i => i.Status == QueueItemStatus.Failed))
            item.Status = QueueItemStatus.Pending;

        UpdateSummary();
    }

    private void CloseClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
