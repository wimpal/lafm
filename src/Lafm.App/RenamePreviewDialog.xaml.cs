using System.Windows;
using Lafm.Core.Rename;

namespace Lafm.App;

public partial class RenamePreviewDialog : Window
{
    public RenamePreviewDialog(RenamePlan plan)
    {
        InitializeComponent();
        TitleText.Text = plan.Title;
        if (plan.HasConflicts)
        {
            var conflictText = string.Join(Environment.NewLine, plan.Conflicts);
            WarningText.Text = plan.HasApplicableRenames
                ? conflictText + Environment.NewLine + Environment.NewLine
                  + "Conflicting items will be skipped. Apply remaining renames?"
                : conflictText;
        }
        else
            WarningText.Text = string.Join(Environment.NewLine, plan.Warnings);

        WarningText.Visibility = string.IsNullOrWhiteSpace(WarningText.Text)
            ? Visibility.Collapsed
            : Visibility.Visible;
        ItemsGrid.ItemsSource = plan.Items;
        ApplyButton.Content = plan.HasConflicts && plan.HasApplicableRenames
            ? "Apply remaining"
            : "Apply";
        ApplyButton.IsEnabled = !plan.HasConflicts || plan.HasApplicableRenames;
    }

    private void ApplyClick(object sender, RoutedEventArgs e) => DialogResult = true;
}
