using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Lafm.Core.Naming;
using Lafm.Core.Parsing;
using Lafm.Core.Settings;
using Microsoft.Win32;

namespace Lafm.App;

public partial class SettingsWindow : Window
{
    private readonly SettingsStore _store;
    private readonly ObservableCollection<string> _blacklistItems = [];
    private readonly ObservableCollection<NamingProfile> _namingProfiles = [];
    private readonly string _initialSnapshot;
    private bool _suppressProfileEvents;
    private bool _allowClose;

    public AppSettings Settings { get; private set; }
    public IReadOnlyList<string> SaveWarnings { get; private set; } = [];

    public SettingsWindow(SettingsStore store, AppSettings current)
    {
        InitializeComponent();
        _store = store;
        Settings = current;

        PcMoviesBox.Text = current.PcMoviesPath;
        PcDocumentariesBox.Text = current.PcDocumentariesPath;
        PcSeriesBox.Text = current.PcSeriesPath;
        PcBooksBox.Text = current.PcBooksPath;
        NasMoviesBox.Text = current.NasMoviesPath;
        NasDocumentariesBox.Text = current.NasDocumentariesPath;
        NasShowsBox.Text = current.NasShowsPath;
        NasBooksBox.Text = current.NasBooksPath;
        SidecarBox.Text = string.Join(Environment.NewLine, current.SidecarExtensions);
        foreach (var entry in current.TokenBlacklist.OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
            _blacklistItems.Add(entry);
        BlacklistList.ItemsSource = _blacklistItems;
        UpdateBlacklistHeader();
        OpenSubtitlesApiKeyBox.Password = current.OpenSubtitlesApiKey;
        SubtitleLanguagesBox.Text = string.Join(",", current.SubtitleLanguages);
        SubtitleIncludeMachineTranslatedBox.IsChecked = current.SubtitleIncludeMachineTranslated;
        SubtitleDurationWarnBox.Text = current.SubtitleDurationWarnMinutes.ToString();

        foreach (var profile in current.NamingProfiles)
            _namingProfiles.Add(CloneProfile(profile));
        if (_namingProfiles.Count == 0)
            _namingProfiles.Add(CloneProfile(NamingProfile.Default));

        NamingProfileBox.ItemsSource = _namingProfiles;
        var active = _namingProfiles.FirstOrDefault(p =>
            string.Equals(p.Id, current.ActiveNamingProfileId, StringComparison.OrdinalIgnoreCase))
            ?? _namingProfiles[0];
        NamingProfileBox.SelectedItem = active;
        LoadProfileFields(active);
        UpdateNamingPreview();

        BlacklistAddBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                AddBlacklistToken(this, new RoutedEventArgs());
                e.Handled = true;
            }
        };

        _initialSnapshot = CaptureSnapshot();
    }

    private void UpdateBlacklistHeader()
    {
        BlacklistExpander.Header = _blacklistItems.Count == 0
            ? "Token blacklist"
            : $"Token blacklist ({_blacklistItems.Count})";
    }

    private void AddBlacklistToken(object sender, RoutedEventArgs e)
    {
        var entry = TokenBlacklist.NormalizeToken(BlacklistAddBox.Text);
        if (string.IsNullOrEmpty(entry))
            return;

        if (TokenBlacklist.ContainsEntry(_blacklistItems, entry))
        {
            BlacklistAddBox.Clear();
            return;
        }

        var insertIndex = 0;
        while (insertIndex < _blacklistItems.Count
               && string.Compare(_blacklistItems[insertIndex], entry, StringComparison.OrdinalIgnoreCase) < 0)
        {
            insertIndex++;
        }

        _blacklistItems.Insert(insertIndex, entry);
        BlacklistList.SelectedItem = entry;
        BlacklistAddBox.Clear();
        UpdateBlacklistHeader();
    }

    private void RemoveBlacklistToken(object sender, RoutedEventArgs e)
    {
        if (BlacklistList.SelectedItem is not string entry)
            return;

        _blacklistItems.Remove(entry);
        UpdateBlacklistHeader();
    }

    private void BrowsePcMovies(object sender, RoutedEventArgs e) => BrowseFolder(PcMoviesBox);
    private void BrowsePcDocumentaries(object sender, RoutedEventArgs e) => BrowseFolder(PcDocumentariesBox);
    private void BrowsePcSeries(object sender, RoutedEventArgs e) => BrowseFolder(PcSeriesBox);
    private void BrowsePcBooks(object sender, RoutedEventArgs e) => BrowseFolder(PcBooksBox);
    private void BrowseNasMovies(object sender, RoutedEventArgs e) => BrowseFolder(NasMoviesBox);
    private void BrowseNasDocumentaries(object sender, RoutedEventArgs e) => BrowseFolder(NasDocumentariesBox);
    private void BrowseNasShows(object sender, RoutedEventArgs e) => BrowseFolder(NasShowsBox);
    private void BrowseNasBooks(object sender, RoutedEventArgs e) => BrowseFolder(NasBooksBox);

    private static void BrowseFolder(System.Windows.Controls.TextBox box)
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog() == true)
            box.Text = dlg.FolderName;
    }

    private void TestPathsClick(object sender, RoutedEventArgs e)
    {
        var settings = BuildSettingsFromFields();
        var validation = new SettingsValidationService().Validate(settings);
        var message = string.Join(Environment.NewLine,
            validation.Select(v => $"{v.Severity}: {v.Name} - {v.Message}"));
        MessageBox.Show(message, "Settings validation", MessageBoxButton.OK,
            validation.Any(v => v.Severity == SettingsValidationSeverity.Error)
                ? MessageBoxImage.Warning
                : MessageBoxImage.Information);
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        PersistCurrentProfileFields();
        Settings = BuildSettingsFromFields();
        _store.Save(Settings);

        var validation = new SettingsValidationService().Validate(Settings);
        SaveWarnings = validation
            .Where(v => v.Severity != SettingsValidationSeverity.Ok)
            .Select(v => $"{v.Name}: {v.Message}")
            .ToList();

        _allowClose = true;
        DialogResult = true;
    }

    private void WindowClosing(object sender, CancelEventArgs e)
    {
        if (_allowClose || DialogResult == true)
            return;

        if (!IsDirty())
            return;

        var result = MessageBox.Show(
            "You have unsaved settings changes. Save before closing?",
            "Unsaved settings",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question);

        if (result == MessageBoxResult.Cancel)
        {
            e.Cancel = true;
            return;
        }

        if (result == MessageBoxResult.Yes)
        {
            PersistCurrentProfileFields();
            Settings = BuildSettingsFromFields();
            _store.Save(Settings);

            var validation = new SettingsValidationService().Validate(Settings);
            SaveWarnings = validation
                .Where(v => v.Severity != SettingsValidationSeverity.Ok)
                .Select(v => $"{v.Name}: {v.Message}")
                .ToList();

            DialogResult = true;
        }
    }

    private bool IsDirty() =>
        !string.Equals(CaptureSnapshot(), _initialSnapshot, StringComparison.Ordinal);

    private string CaptureSnapshot()
    {
        PersistCurrentProfileFields();
        return string.Join('\n',
            PcMoviesBox.Text.Trim(),
            PcDocumentariesBox.Text.Trim(),
            PcSeriesBox.Text.Trim(),
            PcBooksBox.Text.Trim(),
            NasMoviesBox.Text.Trim(),
            NasDocumentariesBox.Text.Trim(),
            NasShowsBox.Text.Trim(),
            NasBooksBox.Text.Trim(),
            SidecarBox.Text.Trim(),
            string.Join('|', _blacklistItems),
            OpenSubtitlesApiKeyBox.Password.Trim(),
            SubtitleLanguagesBox.Text.Trim(),
            SubtitleIncludeMachineTranslatedBox.IsChecked == true ? "1" : "0",
            SubtitleDurationWarnBox.Text.Trim(),
            NamingProfileBox.SelectedItem is NamingProfile p ? p.Id : "",
            MovieFormatBox.Text.Trim(),
            MovieFormatWithoutYearBox.Text.Trim(),
            EpisodeFormatBox.Text.Trim(),
            EpisodeFormatWithoutTitleBox.Text.Trim(),
            SeasonFormatBox.Text.Trim());
    }

    private void NamingProfileChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressProfileEvents || NamingProfileBox.SelectedItem is not NamingProfile profile)
            return;

        LoadProfileFields(profile);
        UpdateNamingPreview();
    }

    private void NamingFormatChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressProfileEvents)
            return;

        PersistCurrentProfileFields();
        UpdateNamingPreview();
    }

    private void LoadProfileFields(NamingProfile profile)
    {
        _suppressProfileEvents = true;
        MovieFormatBox.Text = profile.MovieFormatWithYear;
        MovieFormatWithoutYearBox.Text = profile.MovieFormatWithoutYear;
        EpisodeFormatBox.Text = profile.EpisodeFormatWithTitle;
        EpisodeFormatWithoutTitleBox.Text = profile.EpisodeFormatWithoutTitle;
        SeasonFormatBox.Text = profile.SeasonFolderFormat;
        _suppressProfileEvents = false;
    }

    private void PersistCurrentProfileFields()
    {
        if (NamingProfileBox.SelectedItem is not NamingProfile profile)
            return;

        profile.MovieFormatWithYear = MovieFormatBox.Text.Trim();
        profile.MovieFormatWithoutYear = MovieFormatWithoutYearBox.Text.Trim();
        profile.EpisodeFormatWithTitle = EpisodeFormatBox.Text.Trim();
        profile.EpisodeFormatWithoutTitle = EpisodeFormatWithoutTitleBox.Text.Trim();
        profile.SeasonFolderFormat = SeasonFormatBox.Text.Trim();
    }

    private void UpdateNamingPreview()
    {
        var profile = BuildProfileFromFields();
        NamingPreviewText.Text =
            $"Movie: {profile.FormatMovie("Alien", 1979)}{Environment.NewLine}" +
            $"Episode: {profile.FormatEpisode("Show", "s01e02", "Pilot")}{Environment.NewLine}" +
            $"Season: {profile.FormatSeason("Show", 4)}";
    }

    private AppSettings BuildSettingsFromFields()
    {
        PersistCurrentProfileFields();
        var activeProfile = NamingProfileBox.SelectedItem as NamingProfile ?? _namingProfiles[0];

        return new AppSettings
        {
            PcMoviesPath = PcMoviesBox.Text.Trim(),
            PcDocumentariesPath = PcDocumentariesBox.Text.Trim(),
            PcSeriesPath = PcSeriesBox.Text.Trim(),
            PcBooksPath = PcBooksBox.Text.Trim(),
            NasMoviesPath = NasMoviesBox.Text.Trim(),
            NasDocumentariesPath = NasDocumentariesBox.Text.Trim(),
            NasShowsPath = NasShowsBox.Text.Trim(),
            NasBooksPath = NasBooksBox.Text.Trim(),
            SidecarExtensions = SidecarBox.Text
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .Select(s => s.StartsWith('.') ? s : "." + s)
                .ToList(),
            VideoExtensions = Settings.VideoExtensions,
            TokenBlacklist = _blacklistItems
                .Concat(Settings.TokenBlacklist)
                .Select(TokenBlacklist.NormalizeToken)
                .Where(s => s.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            OpenSubtitlesApiKey = OpenSubtitlesApiKeyBox.Password.Trim(),
            SubtitleLanguages = SubtitleLanguagesBox.Text
                .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim().ToLowerInvariant())
                .Where(s => s.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList(),
            SubtitleIncludeMachineTranslated = SubtitleIncludeMachineTranslatedBox.IsChecked == true,
            SubtitleDurationWarnMinutes = int.TryParse(SubtitleDurationWarnBox.Text.Trim(), out var warnMinutes)
                && warnMinutes > 0
                ? warnMinutes
                : 3,
            SubtitleMissingIgnorePaths = Settings.SubtitleMissingIgnorePaths,
            DocumentaryFolderTreatments = new Dictionary<string, string>(
                Settings.DocumentaryFolderTreatments,
                StringComparer.OrdinalIgnoreCase),
            SubtitleSpellIgnoreGlobal = [.. Settings.SubtitleSpellIgnoreGlobal],
            SubtitleSpellIgnoreWords = Settings.SubtitleSpellIgnoreWords.ToDictionary(
                pair => pair.Key,
                pair => pair.Value.ToList(),
                StringComparer.OrdinalIgnoreCase),
            ActiveNamingProfileId = activeProfile.Id,
            NamingProfiles = _namingProfiles.Select(CloneProfile).ToList()
        };
    }

    private NamingProfile BuildProfileFromFields() =>
        new()
        {
            MovieFormatWithYear = string.IsNullOrWhiteSpace(MovieFormatBox.Text)
                ? NamingProfile.Default.MovieFormatWithYear
                : MovieFormatBox.Text.Trim(),
            MovieFormatWithoutYear = string.IsNullOrWhiteSpace(MovieFormatWithoutYearBox.Text)
                ? NamingProfile.Default.MovieFormatWithoutYear
                : MovieFormatWithoutYearBox.Text.Trim(),
            EpisodeFormatWithTitle = string.IsNullOrWhiteSpace(EpisodeFormatBox.Text)
                ? NamingProfile.Default.EpisodeFormatWithTitle
                : EpisodeFormatBox.Text.Trim(),
            EpisodeFormatWithoutTitle = string.IsNullOrWhiteSpace(EpisodeFormatWithoutTitleBox.Text)
                ? NamingProfile.Default.EpisodeFormatWithoutTitle
                : EpisodeFormatWithoutTitleBox.Text.Trim(),
            SeasonFolderFormat = string.IsNullOrWhiteSpace(SeasonFormatBox.Text)
                ? NamingProfile.Default.SeasonFolderFormat
                : SeasonFormatBox.Text.Trim()
        };

    private static NamingProfile CloneProfile(NamingProfile profile) =>
        new()
        {
            Id = profile.Id,
            Name = profile.Name,
            MovieFormatWithYear = profile.MovieFormatWithYear,
            MovieFormatWithoutYear = profile.MovieFormatWithoutYear,
            EpisodeFormatWithTitle = profile.EpisodeFormatWithTitle,
            EpisodeFormatWithoutTitle = profile.EpisodeFormatWithoutTitle,
            SeasonFolderFormat = profile.SeasonFolderFormat
        };
}
