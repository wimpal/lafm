using System.Windows;
using Lafm.Core.Parsing;
using Lafm.Core.Settings;
using Microsoft.Win32;

namespace Lafm.App;

public partial class SettingsWindow : Window
{
    private readonly SettingsStore _store;

    public AppSettings Settings { get; private set; }

    public SettingsWindow(SettingsStore store, AppSettings current)
    {
        InitializeComponent();
        _store = store;
        Settings = current;

        PcMoviesBox.Text = current.PcMoviesPath;
        PcSeriesBox.Text = current.PcSeriesPath;
        NasMoviesBox.Text = current.NasMoviesPath;
        NasShowsBox.Text = current.NasShowsPath;
        SidecarBox.Text = string.Join(Environment.NewLine, current.SidecarExtensions);
        BlacklistBox.Text = string.Join(Environment.NewLine, current.TokenBlacklist);
    }

    private void BrowsePcMovies(object sender, RoutedEventArgs e) => BrowseFolder(PcMoviesBox);
    private void BrowsePcSeries(object sender, RoutedEventArgs e) => BrowseFolder(PcSeriesBox);
    private void BrowseNasMovies(object sender, RoutedEventArgs e) => BrowseFolder(NasMoviesBox);
    private void BrowseNasShows(object sender, RoutedEventArgs e) => BrowseFolder(NasShowsBox);

    private static void BrowseFolder(System.Windows.Controls.TextBox box)
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog() == true)
            box.Text = dlg.FolderName;
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        Settings = new AppSettings
        {
            PcMoviesPath = PcMoviesBox.Text.Trim(),
            PcSeriesPath = PcSeriesBox.Text.Trim(),
            NasMoviesPath = NasMoviesBox.Text.Trim(),
            NasShowsPath = NasShowsBox.Text.Trim(),
            SidecarExtensions = SidecarBox.Text
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .Select(s => s.StartsWith('.') ? s : "." + s)
                .ToList(),
            VideoExtensions = Settings.VideoExtensions,
            TokenBlacklist = BlacklistBox.Text
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Select(TokenBlacklist.NormalizeToken)
                .Where(s => s.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList()
        };

        _store.Save(Settings);

        var warnings = _store.ValidatePaths(Settings);
        if (warnings.Count > 0)
        {
            MessageBox.Show(
                string.Join(Environment.NewLine, warnings),
                "Path warnings",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        DialogResult = true;
    }
}

