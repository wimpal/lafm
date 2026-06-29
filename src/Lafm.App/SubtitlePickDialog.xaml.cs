using System.Windows;
using Lafm.Core.Settings;
using Lafm.Core.Subtitles;
using Lafm.App.ViewModels;

namespace Lafm.App;

public partial class SubtitlePickDialog : Window
{
    private readonly Func<bool, Task<IReadOnlyList<SubtitleSearchResult>>> _searchAsync;
    private readonly AppSettings _settings;
    private readonly SubtitleDurationProbeService _probeService;
    private readonly SubtitleContentCache _cache;
    private readonly string _videoDurationLabel;
    private CancellationTokenSource? _probeCts;
    private List<SubtitlePickRowViewModel> _rows = [];
    private bool _quotaReached;

    public SubtitleSearchResult? SelectedResult { get; private set; }

    public SubtitleContentCache ContentCache => _cache;

    public bool IncludeMachineTranslated => IncludeMachineTranslatedBox.IsChecked == true;

    public SubtitlePickDialog(
        string headerText,
        string videoDurationLabel,
        IReadOnlyList<SubtitleSearchResult> initialResults,
        bool includeMachineTranslated,
        AppSettings settings,
        SubtitleDurationProbeService probeService,
        SubtitleContentCache cache,
        Func<bool, Task<IReadOnlyList<SubtitleSearchResult>>> searchAsync)
    {
        InitializeComponent();
        _searchAsync = searchAsync;
        _settings = settings;
        _probeService = probeService;
        _cache = cache;
        _videoDurationLabel = videoDurationLabel;
        HeaderText.Text = headerText;
        IncludeMachineTranslatedBox.IsChecked = includeMachineTranslated;
        SetResults(initialResults);
        ResultsGrid.SelectionChanged += (_, _) => QueueSelectedRowDurationProbe();
        Loaded += (_, _) => QueueSelectedRowDurationProbe();
    }

    private void SetResults(IReadOnlyList<SubtitleSearchResult> results)
    {
        _quotaReached = false;
        _rows = results
            .Select(r => new SubtitlePickRowViewModel(r, _videoDurationLabel))
            .ToList();
        ResultsGrid.ItemsSource = _rows;
        ResultsGrid.SelectedIndex = _rows.Count > 0 ? 0 : -1;
        StatusText.Text = results.Count == 0
            ? "No subtitles found. Try Refresh or adjust languages in Settings."
            : BuildReadyStatus(results.Count);
    }

    private static string BuildReadyStatus(int count) =>
        $"{count} result(s). Select a row to check subtitle duration (uses 1 download). " +
        "OpenSubtitles allows about 5 downloads per 24 hours.";

    private void QueueSelectedRowDurationProbe()
    {
        if (_quotaReached || ResultsGrid.SelectedItem is not SubtitlePickRowViewModel row)
            return;

        if (row.IsDurationKnown)
            return;

        _probeCts?.Cancel();
        _probeCts?.Dispose();
        _probeCts = new CancellationTokenSource();
        var token = _probeCts.Token;
        _ = ProbeSelectedRowAsync(row, token);
    }

    private async Task ProbeSelectedRowAsync(SubtitlePickRowViewModel row, CancellationToken cancellationToken)
    {
        row.SetSubtitleDurationPending();

        try
        {
            var duration = await _probeService
                .ProbeSingleAsync(row.Result, _settings, _cache, cancellationToken)
                .ConfigureAwait(false);

            if (cancellationToken.IsCancellationRequested)
                return;

            await Dispatcher.InvokeAsync(() =>
            {
                row.SetSubtitleDuration(duration);
                StatusText.Text = BuildReadyStatus(_rows.Count);
            });
        }
        catch (OperationCanceledException) { }
        catch (OpenSubtitlesException ex) when (ex.IsQuotaExceeded)
        {
            _quotaReached = true;
            await Dispatcher.InvokeAsync(() =>
            {
                row.SetSubtitleDurationUnavailable();
                foreach (var other in _rows.Where(r => !r.IsDurationKnown))
                    other.SetSubtitleDurationUnavailable();
                StatusText.Text = ex.Message;
            });
        }
        catch (Exception ex)
        {
            await Dispatcher.InvokeAsync(() =>
            {
                row.SetSubtitleDurationUnavailable();
                StatusText.Text = ex.Message;
            });
        }
    }

    private async void RefreshClick(object sender, RoutedEventArgs e)
    {
        try
        {
            StatusText.Text = "Searching...";
            var results = await _searchAsync(IncludeMachineTranslated);
            SetResults(results);
            QueueSelectedRowDurationProbe();
        }
        catch (OpenSubtitlesException ex)
        {
            StatusText.Text = ex.Message;
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
        }
    }

    private void IncludeMachineTranslatedChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
            return;
        RefreshClick(sender, e);
    }

    private void DownloadClick(object sender, RoutedEventArgs e)
    {
        if (ResultsGrid.SelectedItem is not SubtitlePickRowViewModel selected)
        {
            MessageBox.Show(this, "Select a subtitle from the list.", "Download subtitles",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        SelectedResult = selected.Result;
        DialogResult = true;
    }

    protected override void OnClosed(EventArgs e)
    {
        _probeCts?.Cancel();
        _probeCts?.Dispose();
        base.OnClosed(e);
    }
}
