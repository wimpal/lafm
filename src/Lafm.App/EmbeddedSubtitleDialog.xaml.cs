using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using Lafm.Core.Subtitles;

namespace Lafm.App;

public sealed class EmbeddedSubtitleRow : INotifyPropertyChanged
{
    private bool _isSelected;

    public int StreamIndex { get; }
    public string Language { get; }
    public string Title { get; }
    public string CodecName { get; }
    public string DisplayCodec { get; }
    public bool IsTextBased { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public EmbeddedSubtitleRow(EmbeddedSubtitleStream stream)
    {
        StreamIndex = stream.StreamIndex;
        Language = stream.Language ?? "—";
        Title = stream.Title ?? string.Empty;
        CodecName = stream.CodecName;
        DisplayCodec = stream.DisplayCodec;
        IsTextBased = stream.IsTextBased;
    }
}

public partial class EmbeddedSubtitleDialog : Window
{
    private readonly string _videoPath;
    private ObservableCollection<EmbeddedSubtitleRow> _rows = [];

    public List<string> ExtractedPaths { get; } = [];

    public EmbeddedSubtitleDialog(string videoPath, IReadOnlyList<EmbeddedSubtitleStream> streams)
    {
        InitializeComponent();
        _videoPath = videoPath;
        HeaderText.DataContext = $"Embedded subtitle streams in {System.IO.Path.GetFileName(videoPath)}";
        SetStreams(streams);
    }

    private void SetStreams(IReadOnlyList<EmbeddedSubtitleStream> streams)
    {
        _rows = new ObservableCollection<EmbeddedSubtitleRow>(
            streams.Select(s => new EmbeddedSubtitleRow(s)));
        StreamsGrid.ItemsSource = _rows;
        StatusText.Text = $"{streams.Count} embedded subtitle stream(s) found.";
    }

    private async void ExtractClick(object sender, RoutedEventArgs e)
    {
        var selected = _rows.Where(r => r.IsSelected && r.IsTextBased).ToList();
        if (selected.Count == 0)
        {
            StatusText.Text = "Select at least one text-based subtitle stream to extract.";
            return;
        }

        SetBusy(true);
        var extracted = 0;
        foreach (var row in selected)
        {
            var lang = row.Language == "—" ? string.Empty : row.Language;
            var outputPath = SubtitleSidecarPathBuilder.Build(_videoPath, lang);

            if (System.IO.File.Exists(outputPath))
            {
                var overwrite = MessageBox.Show(
                    $"{System.IO.Path.GetFileName(outputPath)} already exists. Overwrite?",
                    "File exists",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                if (overwrite != MessageBoxResult.Yes)
                    continue;
            }

            var result = await EmbeddedSubtitleProbe.ExtractAsync(_videoPath, row.StreamIndex, outputPath);
            if (result.Success)
            {
                ExtractedPaths.Add(outputPath);
                extracted++;
            }
            else
            {
                StatusText.Text = $"Failed to extract stream #{row.StreamIndex}: {result.Message}";
            }
        }

        SetBusy(false);
        if (extracted > 0)
            StatusText.Text = $"Extracted {extracted} subtitle(s) as .srt sidecar(s).";
    }

    private async void DeleteClick(object sender, RoutedEventArgs e)
    {
        var selected = _rows.Where(r => r.IsSelected).ToList();
        if (selected.Count == 0)
        {
            StatusText.Text = "Select at least one subtitle stream to delete.";
            return;
        }

        var confirm = MessageBox.Show(
            "This will remux the video file without the selected subtitle streams. " +
            "Video and audio are not re-encoded. Continue?",
            "Delete embedded subtitles",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes)
            return;

        SetBusy(true);
        var indices = selected.Select(r => r.StreamIndex).ToList();
        var result = await EmbeddedSubtitleProbe.RemoveStreamsAsync(_videoPath, indices);
        SetBusy(false);

        if (result.Success)
        {
            StatusText.Text = result.Message;
            await RefreshStreamsAsync();
        }
        else
        {
            StatusText.Text = $"Delete failed: {result.Message}";
        }
    }

    private async Task RefreshStreamsAsync()
    {
        var streams = await EmbeddedSubtitleProbe.ListStreamsAsync(_videoPath);
        SetStreams(streams);
    }

    private void CloseClick(object sender, RoutedEventArgs e) => Close();

    private void SetBusy(bool busy)
    {
        ExtractButton.IsEnabled = !busy;
        DeleteButton.IsEnabled = !busy;
        StreamsGrid.IsEnabled = !busy;
        if (busy)
            StatusText.Text = "Working…";
    }
}
