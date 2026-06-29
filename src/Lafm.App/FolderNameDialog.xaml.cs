using System.Windows;

namespace Lafm.App;

public partial class FolderNameDialog : Window
{
    public string FolderName => NameBox.Text;

    public FolderNameDialog(string prompt, string initialName = "")
    {
        InitializeComponent();
        PromptText.Text = prompt;
        NameBox.Text = initialName;
        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    private void OkClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            MessageBox.Show(this, "Enter a folder name.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        DialogResult = true;
    }
}
