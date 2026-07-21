using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Lafm.App.ViewModels;
using Lafm.Core.Activity;
using Microsoft.Win32;

namespace Lafm.App;

public partial class ActivityLogDialog : Window
{
    private readonly ActivityLogService _activityLogService;
    private readonly ObservableCollection<ActivityLogRowViewModel> _rows = [];

    public ActivityLogDialog(ActivityLogService activityLogService)
    {
        _activityLogService = activityLogService;
        InitializeComponent();

        CategoryBox.Items.Add("All");
        foreach (ActivityCategory category in Enum.GetValues<ActivityCategory>())
            CategoryBox.Items.Add(category.ToString());
        CategoryBox.SelectedIndex = 0;

        RefreshRows();
    }

    private void RefreshRows()
    {
        var search = FilterBox.Text?.Trim();
        ActivityCategory? category = null;
        if (CategoryBox.SelectedItem is string selected
            && !string.Equals(selected, "All", StringComparison.OrdinalIgnoreCase)
            && Enum.TryParse<ActivityCategory>(selected, out var parsed))
        {
            category = parsed;
        }

        var entries = _activityLogService.Filter(search, category);
        _rows.Clear();
        foreach (var entry in entries)
            _rows.Add(new ActivityLogRowViewModel(entry));

        LogGrid.ItemsSource = _rows;
        SummaryText.Text = $"{_rows.Count} event(s)";
        DetailText.Text = string.Empty;
    }

    private void FilterChanged(object sender, RoutedEventArgs e) => RefreshRows();

    private void SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LogGrid.SelectedItem is not ActivityLogRowViewModel row)
        {
            DetailText.Text = string.Empty;
            return;
        }

        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(row.Path))
            parts.Add(row.Path);
        if (!string.IsNullOrWhiteSpace(row.Detail))
            parts.Add(row.Detail);

        DetailText.Text = parts.Count == 0 ? string.Empty : string.Join(Environment.NewLine, parts);
    }

    private void ExportClick(object sender, RoutedEventArgs e)
    {
        var entries = _rows.Select(r => r.Entry).ToList();
        if (entries.Count == 0)
        {
            MessageBox.Show("Nothing to export.", "Activity log", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Export activity log",
            Filter = "Text file (*.txt)|*.txt|JSON file (*.json)|*.json",
            FileName = $"lafm-activity-{DateTime.Now:yyyyMMdd-HHmm}.txt"
        };

        if (dialog.ShowDialog() != true)
            return;

        var content = dialog.FilterIndex == 2
            ? _activityLogService.ExportJson(entries)
            : _activityLogService.ExportText(entries);
        File.WriteAllText(dialog.FileName, content);
    }

    private void ClearClick(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(
                "Clear all activity log entries?",
                "Activity log",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        _activityLogService.Clear();
        RefreshRows();
    }

    private void CloseClick(object sender, RoutedEventArgs e) => Close();
}
