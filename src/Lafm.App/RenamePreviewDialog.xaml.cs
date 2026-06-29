using System.Windows;
using Lafm.Core.Rename;

namespace Lafm.App;

public partial class RenamePreviewDialog : Window
{
    public RenamePreviewDialog(RenamePlan plan)
    {
        InitializeComponent();
        TitleText.Text = plan.Title;
        WarningText.Text = plan.HasConflicts
            ? string.Join(Environment.NewLine, plan.Conflicts)
            : string.Join(Environment.NewLine, plan.Warnings);
        WarningText.Visibility = string.IsNullOrWhiteSpace(WarningText.Text)
            ? Visibility.Collapsed
            : Visibility.Visible;
        ItemsGrid.ItemsSource = plan.Items;
    }

    private void ApplyClick(object sender, RoutedEventArgs e) => DialogResult = true;
}
