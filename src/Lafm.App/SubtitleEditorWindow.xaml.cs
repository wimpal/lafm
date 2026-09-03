using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Lafm.App.ViewModels;

namespace Lafm.App;

public partial class SubtitleEditorWindow : Window
{
    private readonly SubtitleEditorViewModel _vm;
    private readonly List<TextBox> _loadedCueBoxes = [];

    public SubtitleEditorWindow(SubtitleEditorViewModel viewModel)
    {
        _vm = viewModel;
        DataContext = _vm;
        InitializeComponent();
        Loaded += (_, _) => FindBox.Focus();
        _vm.ScrollToCueRequested += idx =>
        {
            if (idx >= 0 && idx < CueGrid.Items.Count)
            {
                CueGrid.ScrollIntoView(CueGrid.Items[idx]);
                CueGrid.SelectedIndex = idx;
                CueGrid.Focus();
            }
        };
        _vm.IgnoreLexiconChanged += OnIgnoreLexiconChanged;

        // Apply lexicon to the hidden SpellProbe used by "Next error"
        ApplyLexicon(SpellProbe);
    }

    private void CueTextBox_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox tb)
            return;

        try { tb.Language = XmlLanguage.GetLanguage(_vm.SelectedLanguage); }
        catch { tb.Language = XmlLanguage.GetLanguage("en-US"); }

        // Keep spell underlines, but never let WPF open its own white EditorContextMenu.
        tb.ContextMenu = new ContextMenu { Visibility = Visibility.Collapsed };

        ApplyLexicon(tb);
        _loadedCueBoxes.Add(tb);
        tb.Unloaded += CueTextBox_Unloaded;
    }

    private void CueTextBox_Unloaded(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb)
            _loadedCueBoxes.Remove(tb);
    }

    private void ApplyLexicon(TextBox tb)
    {
        var uri = _vm.IgnoreLexiconUri;
        if (uri is null)
            return;

        var dicts = SpellCheck.GetCustomDictionaries(tb);
        if (!dicts.Contains(uri))
            dicts.Add(uri);
    }

    private void OnIgnoreLexiconChanged(Uri uri)
    {
        // Refresh all visible cue textboxes + SpellProbe
        foreach (var tb in _loadedCueBoxes)
        {
            var dicts = SpellCheck.GetCustomDictionaries(tb);
            dicts.Clear();
            dicts.Add(uri);
        }

        var probeDicts = SpellCheck.GetCustomDictionaries(SpellProbe);
        probeDicts.Clear();
        probeDicts.Add(uri);
    }

    private void CueTextBox_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBox tb)
            return;

        e.Handled = true;

        var index = tb.GetCharacterIndexFromPoint(e.GetPosition(tb), true);
        if (index >= 0)
            tb.CaretIndex = index;

        ShowCueMenu(tb);
    }

    private void ShowCueMenu(TextBox tb)
    {
        CueMenuPanel.Children.Clear();

        var error = tb.GetSpellingError(tb.CaretIndex);
        string? misspelledWord = null;

        if (error != null)
        {
            // Extract the misspelled word for the "Add to ignore list" button
            var errStart = tb.GetSpellingErrorStart(tb.CaretIndex);
            var errLength = tb.GetSpellingErrorLength(tb.CaretIndex);
            if (errStart >= 0 && errLength > 0)
                misspelledWord = tb.Text.Substring(errStart, errLength);

            foreach (var suggestion in error.Suggestions)
            {
                var text = suggestion;
                CueMenuPanel.Children.Add(CreateMenuButton(text, () => error.Correct(text), bold: true));
            }

            CueMenuPanel.Children.Add(CreateMenuSeparator());

            CueMenuPanel.Children.Add(CreateMenuButton("Ignore All", () => error.IgnoreAll()));

            if (misspelledWord != null)
            {
                var word = misspelledWord;
                CueMenuPanel.Children.Add(CreateMenuButton(
                    $"Add \"{word}\" to ignore list",
                    () =>
                    {
                        _vm.AddSpellIgnoreWord(word);
                        error.IgnoreAll();
                    }));
                CueMenuPanel.Children.Add(CreateMenuButton(
                    $"Add \"{word}\" to global ignore list",
                    () =>
                    {
                        _vm.AddGlobalSpellIgnoreWord(word);
                        error.IgnoreAll();
                    }));
            }

            CueMenuPanel.Children.Add(CreateMenuSeparator());
        }

        CueMenuPanel.Children.Add(CreateMenuButton("Cut", () => ApplicationCommands.Cut.Execute(null, tb),
            ApplicationCommands.Cut.CanExecute(null, tb)));
        CueMenuPanel.Children.Add(CreateMenuButton("Copy", () => ApplicationCommands.Copy.Execute(null, tb),
            ApplicationCommands.Copy.CanExecute(null, tb)));
        CueMenuPanel.Children.Add(CreateMenuButton("Paste", () => ApplicationCommands.Paste.Execute(null, tb),
            ApplicationCommands.Paste.CanExecute(null, tb)));

        CueMenuPopup.IsOpen = true;
    }

    private Button CreateMenuButton(string text, Action onClick, bool enabled = true, bool bold = false)
    {
        var label = new TextBlock
        {
            Text = text,
            Foreground = (Brush)FindResource("LafmForegroundBrush"),
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal
        };

        var button = new Button
        {
            Content = label,
            Style = (Style)FindResource("CueMenuItemButton"),
            IsEnabled = enabled
        };
        button.Click += (_, _) =>
        {
            CueMenuPopup.IsOpen = false;
            onClick();
        };
        return button;
    }

    private Border CreateMenuSeparator() => new()
    {
        Height = 1,
        Margin = new Thickness(8, 4, 8, 4),
        Background = (Brush)FindResource("LafmBorderBrush")
    };

    private int _lastErrorCueIndex;

    private void OnNextSpellingError(object sender, RoutedEventArgs e)
    {
        var rows = _vm.CueRows;
        if (rows.Count == 0)
            return;

        try { SpellProbe.Language = XmlLanguage.GetLanguage(_vm.SelectedLanguage); }
        catch { SpellProbe.Language = XmlLanguage.GetLanguage("en-US"); }

        var startIndex = _lastErrorCueIndex < rows.Count ? _lastErrorCueIndex : 0;

        for (var i = 0; i < rows.Count; i++)
        {
            var idx = (startIndex + i) % rows.Count;
            SpellProbe.Text = rows[idx].Text ?? string.Empty;

            var errIdx = SpellProbe.GetNextSpellingErrorCharacterIndex(0, System.Windows.Documents.LogicalDirection.Forward);
            if (errIdx >= 0)
            {
                _vm.SelectedCueIndex = idx;
                CueGrid.ScrollIntoView(CueGrid.Items[idx]);
                CueGrid.Focus();
                _lastErrorCueIndex = (idx + 1) % rows.Count;
                var spellingError = SpellProbe.GetSpellingError(errIdx);
                var word = spellingError is not null
                    ? SpellProbe.Text.Substring(errIdx, SpellProbe.GetSpellingErrorLength(errIdx))
                    : "?";
                _vm.StatusMessage = $"Spelling error at cue {idx + 1}: \"{word}\"";
                return;
            }
        }

        _vm.StatusMessage = "No spelling errors found.";
        _lastErrorCueIndex = 0;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_vm.ConfirmDiscardIfDirty())
            e.Cancel = true;
    }

    public string? EditedPath => _vm.IsDirty ? null : _vm.LoadedPath;
}
