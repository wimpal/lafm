using System.Collections.ObjectModel;
using System.Windows;
using Lafm.Core.Media;
using Lafm.Core.State;

namespace Lafm.App;

public partial class HealthChecklistDialog : Window
{
    public IReadOnlyList<PreApplyHealthAction> SelectedActions { get; private set; } = [];

    public HealthChecklistDialog(PreApplyHealthChecklist checklist)
    {
        InitializeComponent();
        TitleText.Text = "Issues found before rename";
        ActionsList.ItemsSource = new ObservableCollection<PreApplyHealthAction>(checklist.Actions);
    }

    private void ContinueClick(object sender, RoutedEventArgs e)
    {
        if (ActionsList.ItemsSource is ObservableCollection<PreApplyHealthAction> actions)
            SelectedActions = actions.Where(a => a.IsSelected).ToList();

        DialogResult = true;
    }
}
